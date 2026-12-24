using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceAuth.Endpoints.TenantsEndpointOptions;

/// <summary>The ListTenantImplementations endpoint (FDW-9989).</summary>
[WebMcpTool("list_tenant_implementations", "List the implementations a company may be created as.")]
[TypeOption(typeof(TenantsEndpoints), "ListTenantImplementations")]
public class ListTenantImplementationsOption : TenantsEndpointBase<ListTenantImplementationsEndpoint>
{
}
