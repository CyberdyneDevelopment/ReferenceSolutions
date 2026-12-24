using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceConnections.Endpoints.ConnectionEndpointOptions;

/// <summary>The SetConnectionOrganization endpoint.</summary>
[WebMcpTool("set_connection_organization", "Give a connection to an organization, or to its tenant as a whole.")]
[TypeOption(typeof(ConnectionEndpoints), "SetConnectionOrganization")]
public class SetConnectionOrganizationOption : ConnectionEndpointBase<SetConnectionOrganizationEndpoint>
{
}
