using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceApps.Endpoints.AppEndpointOptions;

/// <summary>The SetConnectionApp endpoint.</summary>
[ExcludeFromCodeCoverage]
[WebMcpTool("set_connection_app", "Put a connection in an app, or take it out of one.")]
[TypeOption(typeof(AppEndpoints), "SetConnectionApp")]
public class SetConnectionAppOption : AppEndpointBase<SetConnectionAppEndpoint>
{
}
