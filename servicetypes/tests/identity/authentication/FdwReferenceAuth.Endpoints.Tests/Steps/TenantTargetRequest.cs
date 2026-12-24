using Fdw.Claims.Abstractions;

namespace FdwReferenceAuth.Endpoints.Tests.Steps;

/// <summary>The request of <see cref="TenantTargetEndpoint"/>: its route's tenant is the target its token's tenant details must reach (FDW-9650).</summary>
public sealed class TenantTargetRequest
{
    /// <summary>Gets or sets the tenant the call acts on.</summary>
    [AuthorizationTarget("tenant")]
    public string TenantId { get; set; } = string.Empty;
}
