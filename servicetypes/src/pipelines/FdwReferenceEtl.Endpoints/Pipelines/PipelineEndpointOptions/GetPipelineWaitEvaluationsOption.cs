using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferencePipelines.Endpoints.PipelineEndpointOptions;

[WebMcpTool("get_pipeline_wait_evaluations", "Read the evaluations on waiting runs a pipeline states.", ReadOnly = true)]
[TypeOption(typeof(PipelineEndpoints), "GetPipelineWaitEvaluations")]
public class GetPipelineWaitEvaluationsOption : PipelineEndpointBase<GetPipelineWaitEvaluationsEndpoint>
{
}
