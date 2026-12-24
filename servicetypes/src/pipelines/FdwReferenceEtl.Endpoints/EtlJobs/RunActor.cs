using System;

namespace FdwReferenceEtlJobs.Endpoints;

/// <summary>Who a started run acts as when its start is judged (FDW-8673): the tenant the trigger settled, and the person, if any.</summary>
/// <param name="TenantId">The tenant the run acts in; none for a relayed call that states none.</param>
/// <param name="PersonId">The person the run acts as: the caller who is a person, or the one a schedule's run-as grant names; none otherwise.</param>
/// <remarks>Public because reference implementations get no InternalsVisibleTo and the test project reaches it.</remarks>
public readonly record struct RunActor(Guid? TenantId, Guid? PersonId);
