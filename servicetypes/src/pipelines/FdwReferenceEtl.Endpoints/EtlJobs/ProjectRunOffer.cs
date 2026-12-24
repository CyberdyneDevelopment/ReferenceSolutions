using System;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Operations.Abstractions.Execution;
using Fdw.Services.Etl.Abstractions.Execution;
using Fdw.Services.Etl.Projects.Execution;
using FdwReferenceEtlJobs.Endpoints.Logging;
using Microsoft.Extensions.Logging;

namespace FdwReferenceEtlJobs.Endpoints;

/// <summary>
/// Offers a project run to the project queue (FDW-5935) and answers what became of it.
/// </summary>
/// <remarks>
/// Public because reference implementations get no InternalsVisibleTo and the test project reaches it. It holds no state and is not registered in the container.
/// </remarks>
public static class ProjectRunOffer
{
    /// <summary>Queues the project run; a queue that is full answers QueueFull.</summary>
    /// <param name="queue">The queue project runs are started from.</param>
    /// <param name="tracker">Ends the run's item when the queue refuses it.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="executionId">The run's item, created before the offer.</param>
    /// <param name="projectName">The project to run.</param>
    /// <param name="triggerSource">What caused the run.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>Queued when the queue took the run; QueueFull, with the reason, when it did not and the run's item has been closed Failed with that code.</returns>
    public static async Task<UnifiedTriggerResponse> Offer(
        ProjectExecutionQueue queue, IExecutionTracker tracker, ILogger logger, Guid executionId, string projectName, string triggerSource, CancellationToken cancellationToken = default)
    {
        var enqueued = await queue.Enqueue(
            new ProjectExecutionRequest { ExecutionId = executionId, ProjectName = projectName, TriggerSource = triggerSource }, cancellationToken).ConfigureAwait(false);
        if (!enqueued)
        {
            // The run's item is closed as a pipeline run's is (FDW-4277, FDW-5935): left Scheduled it would stay open for ever, although the caller was told the run was refused.
            return await RunRefusal.Busy(
                tracker, logger, executionId, projectName,
                PipelineEnqueueResult.Full(EtlServerLog.UnifiedTriggerQueueFull(logger, "project", projectName).Message)).ConfigureAwait(false);
        }

        EtlServerLog.ProjectExecutionQueued(logger, projectName, executionId);
        return new UnifiedTriggerResponse { ExecutionId = executionId, Status = "Queued" };
    }
}
