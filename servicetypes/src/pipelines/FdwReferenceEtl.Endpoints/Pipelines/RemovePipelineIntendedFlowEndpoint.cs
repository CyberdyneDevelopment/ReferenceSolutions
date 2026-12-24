using System.Diagnostics.CodeAnalysis;
using Fdw.Data.DataSets.Abstractions;
using Fdw.Services.Pipelines.Abstractions;
using Fdw.Services.Pipelines.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferencePipelines.Endpoints;

/// <summary>
/// Endpoint to remove one thing an abstract pipeline said it would read or write (FDW-8724).
/// Sealed closure of the base class from Fdw.Services.Pipelines.Endpoints.
/// </summary>
[ExcludeFromCodeCoverage]
public class RemovePipelineIntendedFlowEndpoint : RemovePipelineIntendedFlowEndpointBase
{
    /// <inheritdoc />
    public RemovePipelineIntendedFlowEndpoint(
        IPipelineConfigurationProvider provider, IDataSetConfigurationProvider dataSets, ILogger<RemovePipelineIntendedFlowEndpoint> logger)
        : base(logger, provider, dataSets)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("Pipelines");
    }
}
