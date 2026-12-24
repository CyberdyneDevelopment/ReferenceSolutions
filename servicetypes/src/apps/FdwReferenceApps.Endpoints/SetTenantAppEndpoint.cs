using System.Diagnostics.CodeAnalysis;
using Fdw.Operations.Abstractions.Audit;
using Fdw.Services.Apps;
using Fdw.Services.Apps.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceApps.Endpoints;

/// <summary>Switches an app on or off for a tenant (FDW-9996).</summary>
[ExcludeFromCodeCoverage]
public class SetTenantAppEndpoint : SetTenantAppEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="SetTenantAppEndpoint"/> class.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="access">Changes which apps a tenant has.</param>
    /// <param name="audit">Records the change.</param>
    public SetTenantAppEndpoint(ILogger<SetTenantAppEndpoint> logger, IAppAccessProvider access, IAdministrativeAudit audit)
        : base(logger, access, audit)
    {
    }
}
