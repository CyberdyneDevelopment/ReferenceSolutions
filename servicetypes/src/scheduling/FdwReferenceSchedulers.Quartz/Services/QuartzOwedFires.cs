using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Operations.Abstractions.Execution;
using Fdw.Results;
using Fdw.Services.Abstractions;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Scheduling.Abstractions;
using Fdw.Services.Scheduling.Abstractions.Configuration;
using FdwReferenceSchedulers.Quartz.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Quartz;

namespace FdwReferenceSchedulers.Quartz.Services;

/// <summary>Gives Quartz the open fires it does not hold (FDW-10397).</summary>
public sealed class QuartzOwedFires
{
    /// <summary>The job group of the fires sent again.</summary>
    public const string JobGroup = "OwedFires";

    private readonly ISchedulerFactory _schedulers;
    private readonly IServiceScopeFactory _scopes;
    private readonly IScheduleConfigurationProvider _schedules;
    private readonly TimeProvider _time;
    private readonly ILogger<QuartzOwedFires> _logger;

    /// <summary>Initializes a new instance of the <see cref="QuartzOwedFires"/> class.</summary>
    /// <param name="schedulers">The Quartz schedulers.</param>
    /// <param name="scopes">Opens the scope the execution tracker is read in.</param>
    /// <param name="schedules">The schedules.</param>
    /// <param name="time">The clock.</param>
    /// <param name="logger">The logger.</param>
    public QuartzOwedFires(
        ISchedulerFactory schedulers, IServiceScopeFactory scopes, IScheduleConfigurationProvider schedules, TimeProvider time, ILogger<QuartzOwedFires>? logger = null)
    {
        _schedulers = schedulers ?? throw new ArgumentNullException(nameof(schedulers));
        _scopes = scopes ?? throw new ArgumentNullException(nameof(scopes));
        _schedules = schedules ?? throw new ArgumentNullException(nameof(schedules));
        _time = time ?? throw new ArgumentNullException(nameof(time));
        _logger = logger ?? NullLogger<QuartzOwedFires>.Instance;
    }

    /// <summary>Reads when a schedule's newest fire was due.</summary>
    /// <param name="scheduleId">The schedule's Id.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The due time, or null.</returns>
    public async Task<IGenericResult<DateTimeOffset?>> LastDue(Guid scheduleId, CancellationToken cancellationToken = default)
    {
        await using var scope = _scopes.CreateAsyncScope();
        return await new OwedFires(scope.ServiceProvider.GetRequiredService<IExecutionTracker>()).LastDue(scheduleId, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Sends the open fires again.</summary>
    /// <param name="configured">The configured schedules.</param>
    /// <param name="scheduler">The scheduler's configuration.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Success, or why the open fires could not be read.</returns>
    public async Task<IGenericResult> SendAgain(
        IReadOnlyList<IScheduleImplementationConfiguration> configured, ISchedulerImplementationConfiguration scheduler, CancellationToken cancellationToken = default)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var owed = new OwedFires(scope.ServiceProvider.GetRequiredService<IExecutionTracker>());
        var accessor = scope.ServiceProvider.GetRequiredService<IAuthenticationContextAccessor>();
        var open = await owed.List(cancellationToken).ConfigureAwait(false);
        if (open.IsFailure || open.Value is not { } fires)
        {
            return open;
        }

        if (fires.Count == 0)
        {
            return GenericResult.Success();
        }

        var quartz = await _schedulers.GetScheduler(cancellationToken).ConfigureAwait(false);

        // Read after the list: a fire that ended in between is found ended when it is taken up.
        var firing = (await quartz.GetCurrentlyExecutingJobs(cancellationToken).ConfigureAwait(false))
            .Select(job => job.MergedJobDataMap.TryGetValue(ScheduledPipelineJob.ScheduleIdKey, out var key) ? key as string : null)
            .ToHashSet(StringComparer.Ordinal);
        foreach (var fire in fires)
        {
            var schedule = configured.FirstOrDefault(candidate => candidate.Id == fire.ScheduleId);
            if (schedule is not null && firing.Contains(ScheduleKeys.Of(schedule)))
            {
                continue;
            }

            if (schedule is { IsEnabled: true })
            {
                await Send(quartz, schedule, scheduler, fire, cancellationToken).ConfigureAwait(false);
                continue;
            }

            using var tenant = new SystemAuthenticationContextScope(accessor, fire.TenantId);
            await CancelUnlessLeftOut(owed, schedule, fire, cancellationToken).ConfigureAwait(false);
        }

        return GenericResult.Success();
    }

    private async Task Send(
        IScheduler quartz, IScheduleImplementationConfiguration schedule, ISchedulerImplementationConfiguration scheduler, OwedFire fire, CancellationToken cancellationToken)
    {
        var now = _time.GetUtcNow();
        var due = fire.LastFailedAt is { } failedAt && failedAt.AddSeconds(schedule.RetryDelaySeconds) is var next && next > now ? next : now;
        var trigger = ScheduledPipelineJob.RetryTrigger(ScheduleKeys.Of(schedule), fire.DueAt, fire.FailedAttempts, fire.ItemId, due).Build();
        try
        {
            if (await quartz.CheckExists(trigger.Key, cancellationToken).ConfigureAwait(false))
            {
                return;
            }

            // A job of its own: a Once schedule that has fired has none left.
            var job = JobBuilder.Create<ScheduledPipelineJob>()
                .WithIdentity(trigger.Key.Name, JobGroup)
                .UsingJobData(ScheduledPipelineJob.ProcessIdKey, schedule.PipelineId.ToString("D", CultureInfo.InvariantCulture))
                .UsingJobData(ScheduledPipelineJob.ScheduleIdKey, ScheduleKeys.Of(schedule))
                .UsingJobData(ScheduledPipelineJob.DataStoreNameKey, scheduler.DataStoreName)
                .UsingJobData(ScheduledPipelineJob.PathNameKey, scheduler.PathName)
                .UsingJobData(ScheduledPipelineJob.ScheduleContainerNameKey, scheduler.ScheduleContainerName)
                .Build();
            await quartz.ScheduleJob(job, trigger, cancellationToken).ConfigureAwait(false);
        }
        catch (SchedulerException ex)
        {
            QuartzSchedulingLog.RetryNotScheduled(_logger, schedule.Name, fire.FailedAttempts, ex.Message);
            return;
        }

        QuartzSchedulingLog.OwedFireSentAgain(_logger, schedule.Name, fire.DueAt, fire.FailedAttempts, due);
    }

    // A schedule missing from the list can be one that could not be read, so it is looked up by its Id.
    private async Task CancelUnlessLeftOut(OwedFires owed, IScheduleImplementationConfiguration? schedule, OwedFire fire, CancellationToken cancellationToken)
    {
        if (schedule is null)
        {
            // The schedule's record only (FDW-10803): this looks it up by Id to tell one that could not be read from one that is gone,
            // never a member another domain fills, so the read needs no DescriptionLanguage. The level and the tenant it reads under are unchanged.
            var found = await _schedules.Get(fire.ScheduleId, ConfigurationLevels.WholeAggregate, ConfigurationReadOptions.WithoutFilledMembers, cancellationToken).ConfigureAwait(false);
            if (found.IsFailure || found.Value is not null)
            {
                QuartzSchedulingLog.OwedFireScheduleNotRead(_logger, fire.ScheduleId, fire.DueAt, found.CurrentMessage);
                return;
            }
        }

        var reason = GenericResult.Failure(QuartzSchedulingLog.OwedFireCancelled(_logger, fire.ScheduleId, fire.DueAt));
        var closed = await owed.Cancel(fire.ItemId, reason, cancellationToken).ConfigureAwait(false);
        if (closed.IsFailure)
        {
            QuartzSchedulingLog.OwedFireNotChanged(_logger, fire.ItemId, closed.CurrentMessage);
        }
    }
}
