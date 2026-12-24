using FastEndpoints;

namespace FdwReferenceAuth.Endpoints.Tests.Steps;

/// <summary>
/// A route of EndpointAuthorizationTargets.feature (FDW-9651) whose request declares its tenant as a target. It answers 204 when a call reaches
/// it, so a call that is refused is refused by the checks the host attached, never by the handler.
/// </summary>
public sealed class TenantTargetEndpoint : Endpoint<TenantTargetRequest>
{
    /// <summary>The route, under the host's prefix.</summary>
    public const string Route = "/target-checks/tenants/{TenantId}";

    /// <inheritdoc />
    public override void Configure()
    {
        Get(Route);
        Policies("tenants:read");
    }

    /// <inheritdoc />
    public override Task HandleAsync(TenantTargetRequest req, CancellationToken ct) => Send.NoContentAsync(ct);
}
