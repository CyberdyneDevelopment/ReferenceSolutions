using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceApps.Endpoints.AppEndpointOptions;

/// <summary>The SetOrganizationApp endpoint.</summary>
[ExcludeFromCodeCoverage]
[WebMcpTool("set_organization_app", "Take an app of its tenant away from an organization, or give it back.")]
[TypeOption(typeof(AppEndpoints), "SetOrganizationApp")]
public class SetOrganizationAppOption : AppEndpointBase<SetOrganizationAppEndpoint>
{
}
