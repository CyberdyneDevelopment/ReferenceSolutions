using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceApps.Endpoints.AppEndpointOptions;

/// <summary>The ListOrganizationApps endpoint.</summary>
[ExcludeFromCodeCoverage]
[WebMcpTool("list_organization_apps", "List the apps an organization's tenant has, each with whether the organization has it.", ReadOnly = true)]
[TypeOption(typeof(AppEndpoints), "ListOrganizationApps")]
public class ListOrganizationAppsOption : AppEndpointBase<ListOrganizationAppsEndpoint>
{
}
