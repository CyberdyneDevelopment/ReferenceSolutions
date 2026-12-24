using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferencePipelines.Endpoints.PipelineEndpointOptions;

[WebMcpTool("get_schedule_wait_evaluations", "Read the evaluations on waiting runs a schedule states.", ReadOnly = true)]
[TypeOption(typeof(PipelineEndpoints), "GetScheduleWaitEvaluations")]
public class GetScheduleWaitEvaluationsOption : PipelineEndpointBase<GetScheduleWaitEvaluationsEndpoint>
{
}
