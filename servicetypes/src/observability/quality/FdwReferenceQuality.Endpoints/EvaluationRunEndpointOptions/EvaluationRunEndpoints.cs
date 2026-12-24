using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.Web.RestEndpoints.EndpointTypeOptions;
using FdwReferenceEndpoints;

namespace FdwReferenceQuality.Endpoints.EvaluationRunEndpointOptions;

/// <summary>
/// The endpoints over the runs of evaluations.
/// </summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(EndpointGroups), "EvaluationRunEndpoints")]
[TypeCollection(typeof(EvaluationRunEndpointBase), typeof(IEndpointTypeOption), typeof(EvaluationRunEndpoints))]
public partial class EvaluationRunEndpoints : EndpointTypeCollectionBase<EvaluationRunEndpointBase>
{
    /// <inheritdoc />
    public override IEnumerable<IEndpointTypeOption> Members => All();

}
