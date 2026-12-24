using System;
using Fdw.Services.Etl.Abstractions.Execution;
using Fdw.Services.Pipelines.Abstractions.Runs;

namespace FdwReferenceEtlJobs.Endpoints;

/// <summary>
/// The start a trigger or an approval hands the pipeline layer (FDW-6131) for a run whose execution it opened, judged and prepared as a queued request.
/// </summary>
/// <remarks>
/// Public because reference implementations get no InternalsVisibleTo and the test project reaches it. It holds no state and is not registered in the
/// container. The trigger endpoint, the webhook trigger and the approval of a held run all start through it, so the three hand the same start.
/// <para>
/// A start names no person (FDW-6137): <see cref="IPipelineRuns.Start"/> takes the run's person from the authenticated caller, so no request body or
/// parameter can choose who the run acts as. A person's trigger runs as that person; a schedule's fire and a webhook, whose callers are no person, run
/// as their tenant run. Two exceptions, both judged by the server before it opens the run: the release of a held run (<see cref="Release"/>) acts as the person who asked for it, whom the
/// trigger stamped on the request the server kept, never as the approver releasing it; and a schedule's fire (<see cref="Granted"/>) acts as the person the schedule's stored grant names (FDW-6144).
/// </para>
/// </remarks>
public static class PipelineStarts
{
    /// <summary>States a prepared run as a start of an execution its caller opened.</summary>
    /// <param name="request">The run as the caller prepared it.</param>
    /// <param name="tenantId">The tenant the run belongs to, read off the request by the caller.</param>
    /// <returns>The start: the pipeline by id, the run's tenant, roles, cause, schedule, limits and values, and the execution it runs as.</returns>
    public static PipelineStart Of(PipelineExecutionRequest request, Guid tenantId) => new()
    {
        PipelineId = request.PipelineId,
        TriggerSource = request.TriggerSource,
        TenantId = tenantId,
        RunRoles = request.RunRoles,
        Parameters = [],
        ScheduleName = request.ScheduleName,
        ScheduleId = request.ScheduleId,
        TimeoutSeconds = request.TimeoutSeconds,
        TestRowsPerSource = request.TestRowsPerSource,
        AwaitCompletion = false,
        Opened = OpenedOf(request)
    };

    /// <summary>States a schedule's fire whose person the schedule's stored grant names (FDW-6144): the run acts as that person although the caller, the scheduler, is none.</summary>
    /// <param name="request">The run as the trigger prepared it, naming the person its grant gave.</param>
    /// <param name="tenantId">The tenant the run belongs to, read off the request by the caller.</param>
    /// <returns>The start of <see cref="Of"/>, naming the request's person and marked as the person of a stored grant.</returns>
    public static PipelineStart Granted(PipelineExecutionRequest request, Guid tenantId) => Of(request, tenantId) with
    {
        PersonId = request.PersonId,
        Opened = OpenedOf(request) with { ActsAsGrantedPerson = true }
    };

    /// <summary>States the release of a run held for approval: the run acts as the person who asked for it, read from the request the trigger kept.</summary>
    /// <param name="request">The kept request of the held run.</param>
    /// <param name="tenantId">The tenant the run belongs to, read off the request by the caller.</param>
    /// <returns>The start of <see cref="Of"/>, marked as the release of a held run and naming the request's person (or none).</returns>
    public static PipelineStart Release(PipelineExecutionRequest request, Guid tenantId) => Of(request, tenantId) with
    {
        PersonId = request.PersonId,
        Opened = OpenedOf(request) with { ReleasesHeldRun = true }
    };

    private static PipelineStartOpened OpenedOf(PipelineExecutionRequest request) =>
        new(request.ExecutionId, request.Parameters) { IsStored = request.IsStored, StartsOnLiveCopy = request.StartsOnLiveCopy };
}
