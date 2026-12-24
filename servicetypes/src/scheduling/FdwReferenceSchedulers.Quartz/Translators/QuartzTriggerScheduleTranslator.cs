using System;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Results;
using Fdw.Services.Scheduling.Abstractions;
using Quartz;
using FdwReferenceSchedulers.Quartz.Logging;
using FdwReferenceSchedulers.Quartz.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceSchedulers.Quartz.Translators;

/// <summary>Translates <see cref="TriggerScheduleCommand"/> into a Quartz <c>TriggerJob</c> call.</summary>
[TypeOption(typeof(QuartzSchedulingTranslators), "Trigger")]
public sealed class QuartzTriggerScheduleTranslator : QuartzSchedulingTranslatorBase
{
    /// <summary>Initializes a new instance of the <see cref="QuartzTriggerScheduleTranslator"/> class.</summary>
    public QuartzTriggerScheduleTranslator() : base("Trigger")
    {
    }

    /// <inheritdoc />
    public override Task<IGenericResult<QuartzNativeAction>> Translate(
        ISchedulingCommand command, CancellationToken cancellationToken = default)
    {
        if (command is not TriggerScheduleCommand trigger)
        {
            return Task.FromResult(GenericResult<QuartzNativeAction>.Failure(
                QuartzSchedulingLog.NativeCallFailed(NullLogger.Instance, new InvalidOperationException(
                    $"QuartzTriggerScheduleTranslator cannot translate {command.GetType().Name}"), "(unknown)")));
        }

        var jobKey = new JobKey(trigger.ScheduleId, "Schedules");

        QuartzNativeAction action = async (scheduler, ct) =>
        {
            try
            {
                // Why checked first (FDW-8219): a job is stored by the reconciliation pass, so a schedule created or enabled less than a pass ago has
                // none yet, and TriggerJob would throw an engine error that tells the caller nothing.
                if (!await scheduler.CheckExists(jobKey, ct).ConfigureAwait(false))
                {
                    return GenericResult.Failure(QuartzSchedulingLog.ScheduleJobNotStored(NullLogger.Instance, trigger.ScheduleId));
                }

                // A catch-up run (FDW-3788) carries the time it was due in the job data of its own trigger; the job records it as a Catchup due then.
                if (trigger.CatchupDueTime is { } due)
                {
                    var data = new JobDataMap { [ScheduledPipelineJob.CatchupDueKey] = due.ToString("o", System.Globalization.CultureInfo.InvariantCulture) };
                    await scheduler.TriggerJob(jobKey, data, ct).ConfigureAwait(false);
                    return GenericResult.Success();
                }

                // A fire asked for now (FDW-8219) is marked so the job records it as Manual, scheduled for the moment it fired.
                var manual = new JobDataMap { [ScheduledPipelineJob.ManualFireKey] = bool.TrueString };
                await scheduler.TriggerJob(jobKey, manual, ct).ConfigureAwait(false);
                return GenericResult.Success();
            }
            catch (Exception ex)
            {
                return GenericResult.Failure(QuartzSchedulingLog.NativeCallFailed(NullLogger.Instance, ex, trigger.ScheduleId));
            }
        };

        return Task.FromResult(GenericResult<QuartzNativeAction>.Success(action));
    }
}
