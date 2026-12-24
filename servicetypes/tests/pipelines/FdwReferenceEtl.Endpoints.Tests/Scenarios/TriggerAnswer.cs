using Fdw.Results;
using FdwReferenceEtlJobs.Endpoints;

namespace FdwReferenceEtl.Endpoints.Tests.Scenarios;

/// <summary>What the trigger answered, shared by the scenarios of ManualTriggerTenant.feature and RelayedTriggerTenant.feature (FDW-8428, FDW-7410).</summary>
internal sealed class TriggerAnswer
{
    /// <summary>Gets or sets the trigger's answer, or none before a scenario triggers.</summary>
    public IGenericResult<UnifiedTriggerResponse>? Answer { get; set; }
}
