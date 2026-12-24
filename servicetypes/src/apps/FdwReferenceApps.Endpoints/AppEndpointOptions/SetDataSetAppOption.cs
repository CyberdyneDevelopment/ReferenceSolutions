using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceApps.Endpoints.AppEndpointOptions;

/// <summary>The SetDataSetApp endpoint.</summary>
[ExcludeFromCodeCoverage]
[WebMcpTool("set_data_set_app", "Put a data set in an app, or take it out of one.")]
[TypeOption(typeof(AppEndpoints), "SetDataSetApp")]
public class SetDataSetAppOption : AppEndpointBase<SetDataSetAppEndpoint>
{
}
