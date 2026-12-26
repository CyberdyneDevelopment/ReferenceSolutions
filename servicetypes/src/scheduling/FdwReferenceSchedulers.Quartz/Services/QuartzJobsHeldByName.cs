using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Results;
using Fdw.Services.Scheduling.Abstractions;
using FdwReferenceSchedulers.Quartz.Logging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Quartz;
using Quartz.Impl.Matchers;

namespace FdwReferenceSchedulers.Quartz.Services;

/// <summary>Removes the jobs an earlier version stored under schedule names (FDW-10876).</summary>
/// <remarks>Only a persistent Quartz store keeps such jobs over a restart.</remarks>
public sealed class QuartzJobsHeldByName
{
    private const int IdLength = 36;

    private static readonly string[] JobGroups = ["Schedules", QuartzOwedFires.JobGroup];

    private readonly ISchedulerFactory _schedulers;
    private readonly ILogger<QuartzJobsHeldByName> _logger;

    /// <summary>Initializes a new instance of the <see cref="QuartzJobsHeldByName"/> class.</summary>
    /// <param name="schedulers">The Quartz schedulers.</param>
    /// <param name="logger">The logger.</param>
    public QuartzJobsHeldByName(ISchedulerFactory schedulers, ILogger<QuartzJobsHeldByName>? logger = null)
    {
        _schedulers = schedulers;
        _logger = logger ?? NullLogger<QuartzJobsHeldByName>.Instance;
    }

    /// <summary>Removes the jobs, with their triggers and retries.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Success, or why they could not be removed.</returns>
    public async Task<IGenericResult> Remove(CancellationToken cancellationToken = default)
    {
        try
        {
            var quartz = await _schedulers.GetScheduler(cancellationToken).ConfigureAwait(false);
            foreach (var group in JobGroups)
            {
                var jobs = await quartz.GetJobKeys(GroupMatcher<JobKey>.GroupEquals(group), cancellationToken).ConfigureAwait(false);
                foreach (var job in jobs.Where(key => !HoldsId(key.Name)))
                {
                    await quartz.DeleteJob(job, cancellationToken).ConfigureAwait(false);
                    QuartzSchedulingLog.JobHeldByNameRemoved(_logger, job.ToString());
                }
            }

            return GenericResult.Success();
        }
        catch (SchedulerException ex)
        {
            return GenericResult.Failure(QuartzSchedulingLog.JobsHeldByNameNotRemoved(_logger, ex));
        }
    }

    // A schedule's own job is held under the key alone, a fire sent again under the key with the fire's time after it.
    private static bool HoldsId(string jobName) => jobName.Length >= IdLength && ScheduleKeys.TryRead(jobName[..IdLength], out _);
}
