using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceApps.Endpoints.AppEndpointOptions;

/// <summary>The SetTenantApp endpoint.</summary>
[ExcludeFromCodeCoverage]
[WebMcpTool("set_tenant_app", "Give a tenant an app, or take it away.")]
[TypeOption(typeof(AppEndpoints), "SetTenantApp")]
public class SetTenantAppOption : AppEndpointBase<SetTenantAppEndpoint>
{
}
