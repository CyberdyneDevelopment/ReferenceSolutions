using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferencePipelines.Endpoints.PipelineEndpointOptions;

/// <summary>The ListPipelineKeyHolds endpoint.</summary>
[WebMcpTool("list_pipeline_key_holds", "List the held keys: who holds each key, since when and why.", ReadOnly = true)]
[TypeOption(typeof(PipelineEndpoints), "ListPipelineKeyHolds")]
public class ListPipelineKeyHoldsOption : PipelineEndpointBase<ListPipelineKeyHoldsEndpoint>
{
}
