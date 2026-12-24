using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceApps.Endpoints.AppEndpointOptions;

/// <summary>The ListTenantApps endpoint.</summary>
[ExcludeFromCodeCoverage]
[WebMcpTool("list_tenant_apps", "List the apps, each with whether a tenant has it.", ReadOnly = true)]
[TypeOption(typeof(AppEndpoints), "ListTenantApps")]
public class ListTenantAppsOption : AppEndpointBase<ListTenantAppsEndpoint>
{
}
