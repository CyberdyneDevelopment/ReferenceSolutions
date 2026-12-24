using System;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Operations.Abstractions.Execution;
using Fdw.Services.Etl.Abstractions.Execution;
using FdwReferenceEtlJobs.Endpoints.Logging;
using Microsoft.Extensions.Logging;

namespace FdwReferenceEtlJobs.Endpoints;

/// <summary>
/// How a trigger ends the run record of a run it refused (FDW-4277, FDW-5935): the one path every refusal after the record exists goes through, so a
/// refused run's item is never left Scheduled for a host start or a reader to find.
/// </summary>
/// <remarks>
/// Public because reference implementations get no InternalsVisibleTo and the test project reaches it. It holds no state and is not registered in the container.
/// </remarks>
public static class RunRefusal
{
    /// <summary>Ends the run's item as failed with the refusal's code and reason; a close that fails is logged, since the caller is told the refusal either way.</summary>
    /// <param name="tracker">Ends the item.</param>
    /// <param name="logger">The logger a failed close is written to.</param>
    /// <param name="executionId">The run's item.</param>
    /// <param name="runName">The name of the pipeline or project, for the log.</param>
    /// <param name="code">The result code the item ends with.</param>
    /// <param name="reason">Why the run was refused.</param>
    /// <returns>A task that completes when the item has been closed.</returns>
    public static async Task Close(IExecutionTracker tracker, ILogger logger, Guid executionId, string runName, string code, string? reason)
    {
        var closed = await tracker.Complete(executionId, false, code, reason, CancellationToken.None).ConfigureAwait(false);
        if (!closed.IsSuccess)
        {
            EtlServerLog.ExecutionCompleteFailed(logger, executionId, runName, closed.CurrentMessage);
        }
    }

    /// <summary>
    /// Closes a run the queue did not take because the server is busy (the queue is full, or an evaluation on waiting runs that stops new runs fired, FDW-3161) and builds the
    /// answer the caller is given. A run the queue did not take is closed in both cases: left Scheduled, its record would be found at the next host start and the run
    /// begun although the caller was told it was refused. There is no rejected state, so it ends Failed with the refusal's code.
    /// </summary>
    /// <param name="tracker">Ends the item.</param>
    /// <param name="logger">The logger a failed close is written to.</param>
    /// <param name="executionId">The run's item.</param>
    /// <param name="runName">The name of the pipeline or project, for the log.</param>
    /// <param name="refused">What the queue answered.</param>
    /// <returns>The answer: QueueFull when the queue was full, ServerBusy otherwise, with the queue's reason.</returns>
    public static async Task<UnifiedTriggerResponse> Busy(IExecutionTracker tracker, ILogger logger, Guid executionId, string runName, PipelineEnqueueResult refused)
    {
        await Close(tracker, logger, executionId, runName, refused.Code, refused.Reason).ConfigureAwait(false);
        return new UnifiedTriggerResponse
        {
            ExecutionId = executionId,
            Status = string.Equals(refused.Code, PipelineEnqueueResult.QueueFullCode, StringComparison.Ordinal) ? "QueueFull" : "ServerBusy",
            Reason = refused.Reason
        };
    }
}
