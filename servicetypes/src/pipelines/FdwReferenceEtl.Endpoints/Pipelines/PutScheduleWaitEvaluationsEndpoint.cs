using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Etl.Abstractions.Evaluations;
using Fdw.Services.Pipelines.Endpoints;

namespace FdwReferencePipelines.Endpoints;

[ExcludeFromCodeCoverage]
public class PutScheduleWaitEvaluationsEndpoint : PutWaitEvaluationLevelEndpointBase
{
    public PutScheduleWaitEvaluationsEndpoint(IWaitEvaluationStore store)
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
