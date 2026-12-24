using Fdw.Collections.Attributes;

namespace FdwReferencePipelines.Endpoints.PipelineEndpointOptions;

/// <summary>The SubmitAnswer endpoint. Not offered as an agent tool: an answer is a person's, and a tool the run could call would answer for them.</summary>
[TypeOption(typeof(PipelineEndpoints), "SubmitAnswer")]
public class SubmitAnswerOption : PipelineEndpointBase<SubmitAnswerEndpoint>
{
}
