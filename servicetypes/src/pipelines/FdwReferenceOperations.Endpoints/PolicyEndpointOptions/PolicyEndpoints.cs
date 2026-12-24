using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.Web.RestEndpoints.EndpointTypeOptions;
using FdwReferenceEndpoints;

namespace FdwReferencePolicies.Endpoints.PolicyEndpointOptions;

/// <summary>The endpoints over the policies (FDW-9493).</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(EndpointGroups), "PolicyEndpoints")]
[TypeCollection(typeof(PolicyEndpointBase), typeof(IEndpointTypeOption), typeof(PolicyEndpoints))]
public partial class PolicyEndpoints : EndpointTypeCollectionBase<PolicyEndpointBase>
{
    /// <inheritdoc />
    public override IEnumerable<IEndpointTypeOption> Members => All();
}
