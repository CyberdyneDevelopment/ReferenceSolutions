using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferencePipelines.Endpoints.PipelineEndpointOptions;

[WebMcpTool("put_schedule_wait_evaluations", "State the evaluations on waiting runs a schedule states.")]
[TypeOption(typeof(PipelineEndpoints), "PutScheduleWaitEvaluations")]
public class PutScheduleWaitEvaluationsOption : PipelineEndpointBase<PutScheduleWaitEvaluationsEndpoint>
{
}
