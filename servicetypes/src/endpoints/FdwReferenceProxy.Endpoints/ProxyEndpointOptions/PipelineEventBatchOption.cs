using Fdw.Collections.Attributes;

namespace FdwReferenceProxy.Endpoints.ProxyEndpointOptions;

/// <summary>The PipelineEventBatch endpoint: the one door for the pipeline events of a whole tick relayed from a host that serves no hub, in one request (FDW-5249).</summary>
[TypeOption(typeof(ProxyEndpoints), "PipelineEventBatch")]
public class PipelineEventBatchOption : ProxyEndpointBase<PipelineEventBatchEndpoint>
{
}
