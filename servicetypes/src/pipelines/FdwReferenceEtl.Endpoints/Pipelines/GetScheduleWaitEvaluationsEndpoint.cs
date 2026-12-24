using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Etl.Abstractions.Evaluations;
using Fdw.Services.Pipelines.Endpoints;

namespace FdwReferencePipelines.Endpoints;

[ExcludeFromCodeCoverage]
public class GetScheduleWaitEvaluationsEndpoint : GetWaitEvaluationLevelEndpointBase
{
    public GetScheduleWaitEvaluationsEndpoint(IWaitEvaluationStore store)
        : base(store)
    {
    }

    protected override string OwnerKind => WaitEvaluationOwners.Schedule;

    protected override string RoutePath => "/etl/wait-evaluations/schedules/{name}";

    public override void Configure()
    {
        base.Configure();
        Tags("Pipelines");
    }
}
