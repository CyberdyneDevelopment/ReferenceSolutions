using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.Web.RestEndpoints.EndpointTypeOptions;
using FdwReferenceEndpoints;

namespace FdwReferenceEvaluations.Endpoints.EvaluationEndpointOptions;

/// <summary>The endpoints over the evaluations.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(EndpointGroups), "EvaluationEndpoints")]
[TypeCollection(typeof(EvaluationEndpointBase), typeof(IEndpointTypeOption), typeof(EvaluationEndpoints))]
public partial class EvaluationEndpoints : EndpointTypeCollectionBase<EvaluationEndpointBase>
{
    /// <inheritdoc />
    public override IEnumerable<IEndpointTypeOption> Members => All();
}
