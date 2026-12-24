using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferenceApps.Endpoints.AppEndpointOptions;

/// <summary>The CreateApp endpoint.</summary>
[ExcludeFromCodeCoverage]
[WebMcpTool("create_app", "Create an app of one of the app types, made of services that type offers.")]
[TypeOption(typeof(AppEndpoints), "CreateApp")]
public class CreateAppOption : AppEndpointBase<CreateAppEndpoint>
{
}
