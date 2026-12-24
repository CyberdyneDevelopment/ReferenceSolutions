using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferencePipelines.Endpoints.PipelineEndpointOptions;

[WebMcpTool("put_pipeline_wait_evaluations", "State the evaluations on waiting runs a pipeline states.")]
[TypeOption(typeof(PipelineEndpoints), "PutPipelineWaitEvaluations")]
public class PutPipelineWaitEvaluationsOption : PipelineEndpointBase<PutPipelineWaitEvaluationsEndpoint>
{
}
