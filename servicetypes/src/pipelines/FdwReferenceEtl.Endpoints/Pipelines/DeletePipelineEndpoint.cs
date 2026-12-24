using Microsoft.Extensions.Logging;
using Fdw.Services.Pipelines.Abstractions;
using System.Diagnostics.CodeAnalysis;

using Fdw.Services.Data.Abstractions;
using Fdw.Services.Etl.Abstractions.Execution;
using Fdw.Services.Pipelines.Endpoints;

namespace FdwReferencePipelines.Endpoints;

/// <summary>
/// Endpoint to delete a pipeline.
/// Sealed closure of generic base class from Fdw.Services.Pipelines.Endpoints.
/// </summary>
[ExcludeFromCodeCoverage]
public class DeletePipelineEndpoint : DeletePipelineEndpointBase<IPipelineImplementationConfiguration>
{
    /// <inheritdoc />
    public DeletePipelineEndpoint(IPipelineConfigurationProvider provider, IConfigurationGatewayProvider gateways, IPipelineOfferService offers, ILogger<DeletePipelineEndpoint> logger)
        : base(logger, provider, gateways, offers) {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("Pipelines");
    }
}
