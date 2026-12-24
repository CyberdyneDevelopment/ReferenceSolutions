using System;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Results;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Authorization.Abstractions;
using Fdw.Services.Etl.Abstractions.Execution;
using Fdw.Services.Etl.JobTriggerSources;
using Fdw.Services.Pipelines.Runs;

namespace FdwReferenceEtlJobs.Endpoints;

/// <summary>Who a run the trigger starts acts as, and whether that person is the one a schedule's stored grant names (FDW-6144).</summary>
/// <param name="PersonId">The person the run acts as; none when it acts as no person.</param>
/// <param name="FromGrant">Whether the person is the one the schedule's grant names, so the pipeline layer takes the start's person as it does for the release of a held run.</param>
public readonly record struct ActingPerson(Guid? PersonId, bool FromGrant);

/// <summary>
/// Decides who a run the trigger starts acts as (FDW-6144). A caller that is a person keeps their own run, whatever the body says. A scheduled fire from a caller that is no person (the scheduler) acts as
/// the person the schedule's stored grant names, judged now by <see cref="IScheduleRunAs"/>: the grant has not ended, it allows what the run's roles carry and the person may still act. A schedule that
/// stores no grant, and every other trigger, acts as no person, as before. Nothing in the body names a person: it names the schedule, and the person is read from what the schedule stores.
/// </summary>
/// <remarks>Public because reference implementations get no InternalsVisibleTo and the test project reaches it. Not registered in the container: the trigger builds it.</remarks>
public sealed class TriggerActingPerson
{
    private readonly IScheduleRunAs _scheduleRunAs;

    /// <summary>Initializes a new instance of the <see cref="TriggerActingPerson"/> class.</summary>
    /// <param name="scheduleRunAs">Says who a schedule's fire acts as.</param>
    public TriggerActingPerson(IScheduleRunAs scheduleRunAs)
    {
        _scheduleRunAs = scheduleRunAs;
    }

    /// <summary>Decides who the run acts as.</summary>
    /// <param name="caller">The caller of the trigger as its token states it: not the ambient context, which is the relayed tenant's while a service caller's fire is judged (FDW-7410), and that is no person.</param>
    /// <param name="req">What the caller asked to start.</param>
    /// <param name="pipelineName">The pipeline's name, for the refusals to name.</param>
    /// <param name="pipelineId">The pipeline the request resolved to, or none when it resolved to none.</param>
    /// <param name="tenantId">The tenant the run belongs to, or none.</param>
    /// <param name="executionId">The run's execution item; none when it is asked before the run is recorded, which is when the start is judged (FDW-8673).</param>
    /// <param name="cancellationToken">Cancels the reads.</param>
    /// <returns>The person (or none) the run acts as; or the refusal, which closes the run as refused.</returns>
    public async Task<IGenericResult<ActingPerson>> Of(
        IAuthenticationContext caller, UnifiedTriggerRequest req, string pipelineName, Guid? pipelineId, Guid? tenantId, Guid? executionId, CancellationToken cancellationToken = default)
    {
        if (RunPerson.Of(caller) is { } own)
            return GenericResult<ActingPerson>.Success(new ActingPerson(own, false));

        if (!string.Equals(req.TriggerSource, JobTriggerSourceTypes.Scheduled.Name, StringComparison.OrdinalIgnoreCase)
            || req.ScheduleId is not { } scheduleId || pipelineId is not { } pipeline || tenantId is not { } tenant)
            return GenericResult<ActingPerson>.Success(new ActingPerson(null, false));

        var fire = new ScheduledFire(scheduleId, pipeline, pipelineName, tenant, executionId, RunRoleSelection.Chosen(req.RunRoles));
        var resolved = await _scheduleRunAs.Resolve(fire, cancellationToken).ConfigureAwait(false);
        return resolved.IsFailure || resolved.Value is not { } person
            ? resolved.ToNewResult<ActingPerson>()
            : GenericResult<ActingPerson>.Success(new ActingPerson(person.PersonId, person.PersonId is not null));
    }
}
