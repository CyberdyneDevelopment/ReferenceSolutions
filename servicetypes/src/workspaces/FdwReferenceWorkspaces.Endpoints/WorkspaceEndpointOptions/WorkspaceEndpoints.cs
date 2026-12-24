using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.Web.RestEndpoints.EndpointTypeOptions;
using FdwReferenceEndpoints;

namespace FdwReferenceWorkspaces.Endpoints.WorkspaceEndpointOptions;

/// <summary>
/// This app's workspace endpoints. Membership of this collection IS the route table — an endpoint
/// class with no option here compiles and 404s.
/// </summary>
/// <remarks>
/// The collection registers nothing. The note providers, the workspace access policy, the workspace read service and the open-question and discussion services the routes
/// take are registered by <c>Fdw.Services.Workspaces</c>' own service type (<c>DefaultWorkspaceServiceType</c>, FDW-9122), so a host that serves none of these routes has them too.
/// </remarks>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(EndpointGroups), "WorkspaceEndpoints")]
[TypeCollection(typeof(WorkspaceEndpointBase), typeof(IEndpointTypeOption), typeof(WorkspaceEndpoints))]
public partial class WorkspaceEndpoints : EndpointTypeCollectionBase<WorkspaceEndpointBase>
{
    /// <inheritdoc />
    public override IEnumerable<IEndpointTypeOption> Members => All();
}
