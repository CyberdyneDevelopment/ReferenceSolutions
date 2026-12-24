using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Operations.Abstractions.Execution;
using Fdw.Operations.Abstractions.TypeCollections.Execution;
using Fdw.Operations.Abstractions.TypeCollections.ExecutionStateOptions;
using Fdw.Results;

namespace FdwReferenceSchedulers.Quartz.Services;

/// <summary>The fires whose execution item is open (FDW-10397).</summary>
public sealed class OwedFires
{
    // An item moves one valid step at a time.
    private static readonly IExecutionStateType[] ToRunning = [ExecutionStateTypes.Triggered, ExecutionStateTypes.Initialized, ExecutionStateTypes.Running];

    private readonly IExecutionTracker _tracker;

    /// <summary>Initializes a new instance of the <see cref="OwedFires"/> class.</summary>
    /// <param name="tracker">The execution tracker.</param>
    public OwedFires(IExecutionTracker tracker) => _tracker = tracker ?? throw new ArgumentNullException(nameof(tracker));

    /// <summary>Lists the open fires.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The fires.</returns>
    public async Task<IGenericResult<IReadOnlyList<OwedFire>>> List(CancellationToken cancellationToken = default)
    {
        var open = await _tracker.Running(ExecutionItemTypes.ScheduleFire, null, cancellationToken).ConfigureAwait(false);
        if (open.IsFailure)
        {
            return open.ToNewResult<IReadOnlyList<OwedFire>>();
        }

        var owed = new List<OwedFire>();
        foreach (var item in open.Value ?? [])
        {
            if (item.SubjectId is not { } scheduleId || item.DueAt is not { } dueAt)
            {
                continue;
            }

            var events = await _tracker.GetEvents(item.Id, cancellationToken).ConfigureAwait(false);
            if (events.IsFailure)
            {
                return events.ToNewResult<IReadOnlyList<OwedFire>>();
            }

            var failed = (events.Value ?? [])
                .Where(entry => string.Equals(entry.NewState, ExecutionStateTypes.Retrying.Name, StringComparison.Ordinal))
                .Select(entry => entry.Timestamp)
                .ToList();
            owed.Add(new OwedFire(item.Id, scheduleId, item.TenantId, dueAt, failed.Count, failed.Count == 0 ? null : failed.Max()));
        }

        return GenericResult<IReadOnlyList<OwedFire>>.Success(owed);
    }

    /// <summary>Moves a fire's item to Running for another attempt.</summary>
    /// <param name="itemId">The fire's execution item.</param>
    /// <param name="host">The application that fires it.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True when the fire is still owed; false when it has ended.</returns>
    public async Task<IGenericResult<bool>> TakeUp(Guid itemId, string host, CancellationToken cancellationToken = default)
    {
        var read = await _tracker.GetItem(itemId, cancellationToken).ConfigureAwait(false);
        if (read.IsFailure || read.Value is not { } item)
        {
            return read.ToNewResult<bool>();
        }

        if (item.State.IsTerminal)
        {
            return GenericResult<bool>.Success(false);
        }

        foreach (var state in ToRunning.SkipWhile(step => !item.State.CanTransitionTo(step.Name)))
        {
            var moved = await _tracker.TransitionState(itemId, state, message: null, actor: host, cancellationToken).ConfigureAwait(false);
            if (moved.IsFailure)
            {
                return moved.ToNewResult<bool>();
            }
        }

        return GenericResult<bool>.Success(true);
    }

    /// <summary>Keeps a fire's item open after a failed attempt.</summary>
    /// <param name="itemId">The fire's execution item.</param>
    /// <param name="reason">Why the attempt failed.</param>
    /// <param name="host">The application that fired it.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Success, or why the item was not changed.</returns>
    public Task<IGenericResult> PutOff(Guid itemId, string? reason, string host, CancellationToken cancellationToken = default)
        => _tracker.TransitionState(itemId, ExecutionStateTypes.Retrying, reason, host, cancellationToken);

    /// <summary>Closes the item of a fire that is not sent again.</summary>
    /// <param name="itemId">The fire's execution item.</param>
    /// <param name="reason">Why it is not sent.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Success, or why the item was not closed.</returns>
    public Task<IGenericResult> Cancel(Guid itemId, IGenericResult reason, CancellationToken cancellationToken = default)
        => _tracker.Close(itemId, ExecutionStateTypes.Cancelled, reason.ReasonCode(), reason.FailureReason().Message, cancellationToken);

    /// <summary>Reads when a schedule's newest fire was due.</summary>
    /// <param name="scheduleId">The schedule's Id.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The due time; null when there is no fire or a policy skipped it.</returns>
    public async Task<IGenericResult<DateTimeOffset?>> LastDue(Guid scheduleId, CancellationToken cancellationToken = default)
    {
        var last = await _tracker.Last(ExecutionItemTypes.ScheduleFire, scheduleId, cancellationToken).ConfigureAwait(false);
        if (last.IsFailure)
        {
            return last.ToNewResult<DateTimeOffset?>();
        }

        return GenericResult<DateTimeOffset?>.Success(
            last.Value?.Found is [{ } item, ..] && !string.Equals(item.State.Name, ExecutionStateTypes.Skipped.Name, StringComparison.Ordinal) ? item.DueAt : null);
    }
}
