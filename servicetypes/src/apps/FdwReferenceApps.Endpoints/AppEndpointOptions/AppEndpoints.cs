using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.Web.RestEndpoints.EndpointTypeOptions;
using FdwReferenceEndpoints;

namespace FdwReferenceApps.Endpoints.AppEndpointOptions;

/// <summary>
/// The app endpoints.
/// </summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(EndpointGroups), "AppEndpoints")]
[TypeCollection(typeof(AppEndpointBase), typeof(IEndpointTypeOption), typeof(AppEndpoints))]
public partial class AppEndpoints : EndpointTypeCollectionBase<AppEndpointBase>
{
    /// <inheritdoc />
    public override IEnumerable<IEndpointTypeOption> Members => All();
}
