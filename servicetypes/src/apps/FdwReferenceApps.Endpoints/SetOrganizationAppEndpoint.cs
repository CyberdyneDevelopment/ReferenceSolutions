using System.Diagnostics.CodeAnalysis;
using Fdw.Operations.Abstractions.Audit;
using Fdw.Services.Apps;
using Fdw.Services.Apps.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceApps.Endpoints;

/// <summary>Switches an app of its tenant on or off for an organization (FDW-9997).</summary>
[ExcludeFromCodeCoverage]
public class SetOrganizationAppEndpoint : SetOrganizationAppEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="SetOrganizationAppEndpoint"/> class.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="access">Changes which apps an organization has.</param>
    /// <param name="audit">Records the change.</param>
    public SetOrganizationAppEndpoint(ILogger<SetOrganizationAppEndpoint> logger, IAppAccessProvider access, IAdministrativeAudit audit)
        : base(logger, access, audit)
    {
    }
}
