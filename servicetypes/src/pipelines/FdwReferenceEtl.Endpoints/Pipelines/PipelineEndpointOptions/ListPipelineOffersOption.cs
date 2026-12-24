using Fdw.Collections.Attributes;
using Fdw.WebMcp.Abstractions;

namespace FdwReferencePipelines.Endpoints.PipelineEndpointOptions;

/// <summary>The ListPipelineOffers endpoint.</summary>
[WebMcpTool("list_pipeline_offers", "List who a pipeline is offered to (the whole tenant, a person or a role).")]
[TypeOption(typeof(PipelineEndpoints), "ListPipelineOffers")]
public class ListPipelineOffersOption : PipelineEndpointBase<ListPipelineOffersEndpoint>
{
}
