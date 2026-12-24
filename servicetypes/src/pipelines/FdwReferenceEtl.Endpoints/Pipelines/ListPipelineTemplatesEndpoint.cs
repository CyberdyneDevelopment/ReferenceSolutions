using Microsoft.Extensions.Logging;
using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Pipelines;
using Fdw.Services.Pipelines.Endpoints;
using Fdw.Services.Tags;

namespace FdwReferencePipelines.Endpoints;

/// <summary>
/// Endpoint to list the pipelines that are templates.
/// </summary>
[ExcludeFromCodeCoverage]
public class ListPipelineTemplatesEndpoint : ListPipelineTemplatesEndpointBase
{
    /// <inheritdoc />
    public ListPipelineTemplatesEndpoint(
        PipelineServiceConfigurationProvider configProvider,
        ILogger<ListPipelineTemplatesEndpoint> logger,
        ITagService? tags = null)
        : base(logger, configProvider, tags)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("Pipelines");
    }
}
