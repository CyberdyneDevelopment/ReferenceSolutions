using System.Threading;
using System.Threading.Tasks;
using Fdw.Services.Data.Abstractions;
using FdwReferenceSchedulers.Quartz.Logging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Quartz;

namespace FdwReferenceSchedulers.Quartz.Services;

/// <summary>
/// Vetoes every fire of every trigger on a copy of an A/B slot app that is not live (FDW-6055).
/// </summary>
/// <remarks>
/// <para>
/// A job runs only while this copy is live, whatever its Quartz holds: a copy that was live when a swap changed its role keeps the jobs it
/// registered, and a schedule created by a request on a standby copy lands in that copy's Quartz. The role is read on every fire, because a swap
/// changes a running copy's role. A copy that is standby vetoes the fire and says so (Trace); a copy that cannot learn its role vetoes it too,
/// and says so as a Warning, because running it risks the double fire the gate exists to stop and the role is read again on the next fire.
/// An unreadable role is never read as standby.
/// </para>
/// <para>
/// The job store advances a trigger to its next fire time when it fires, before listeners are asked, so a vetoed fire is not caught up later and
/// a copy that turns live runs only the fires after it did.
/// </para>
/// </remarks>
public sealed class SlotRoleTriggerListener : ITriggerListener
{
    private readonly ISlotRole _role;
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="SlotRoleTriggerListener"/> class.</summary>
    /// <param name="role">The role of this copy.</param>
    /// <param name="logger">The logger.</param>
    public SlotRoleTriggerListener(ISlotRole role, ILogger<SlotRoleTriggerListener>? logger = null)
    {
        _role = role;
        _logger = logger ?? NullLogger<SlotRoleTriggerListener>.Instance;
    }

    /// <inheritdoc />
    public string Name => nameof(SlotRoleTriggerListener);

    /// <inheritdoc />
    public Task TriggerFired(ITrigger trigger, IJobExecutionContext context, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    /// <inheritdoc />
    public Task<bool> VetoJobExecution(ITrigger trigger, IJobExecutionContext context, CancellationToken cancellationToken = default)
    {
        var read = _role.BackgroundWorkMayRun();
        if (read.IsFailure)
        {
            QuartzSchedulingLog.FireSkippedRoleUnreadable(_logger, trigger.Key.ToString(), context.JobDetail.Key.ToString(), read.CurrentMessage);
            return Task.FromResult(true);
        }

        if (read.Value)
            return Task.FromResult(false);

        QuartzSchedulingLog.FireVetoedStandby(_logger, trigger.Key.ToString(), context.JobDetail.Key.ToString());
        return Task.FromResult(true);
    }

    /// <inheritdoc />
    public Task TriggerMisfired(ITrigger trigger, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    /// <inheritdoc />
    public Task TriggerComplete(ITrigger trigger, IJobExecutionContext context, SchedulerInstruction triggerInstructionCode, CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}
