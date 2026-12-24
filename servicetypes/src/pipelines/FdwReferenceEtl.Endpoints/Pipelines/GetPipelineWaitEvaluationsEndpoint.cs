using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Etl.Abstractions.Evaluations;
using Fdw.Services.Pipelines.Endpoints;

namespace FdwReferencePipelines.Endpoints;

[ExcludeFromCodeCoverage]
public class GetPipelineWaitEvaluationsEndpoint : GetWaitEvaluationLevelEndpointBase
{
    public GetPipelineWaitEvaluationsEndpoint(IWaitEvaluationStore store)
        : base(store)
    {
    }

    protected override string OwnerKind => WaitEvaluationOwners.Pipeline;

    protected override string RoutePath => "/etl/wait-evaluations/pipelines/{name}";

    public override void Configure()
    {
        base.Configure();
        Tags("Pipelines");
    }
}
