using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Etl.Abstractions.Evaluations;
using Fdw.Services.Pipelines.Endpoints;

namespace FdwReferencePipelines.Endpoints;

[ExcludeFromCodeCoverage]
public class GetServerWaitEvaluationsEndpoint : GetWaitEvaluationLevelEndpointBase
{
    public GetServerWaitEvaluationsEndpoint(IWaitEvaluationStore store)
        : base(store)
    {
    }

    protected override string OwnerKind => WaitEvaluationOwners.Server;

    protected override string RoutePath => "/etl/wait-evaluations/server";

    public override void Configure()
    {
        base.Configure();
        Tags("Pipelines");
    }
}
