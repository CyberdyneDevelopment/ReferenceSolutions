using System.Diagnostics.CodeAnalysis;
using Fdw.Data.DataSets.Abstractions;
using Fdw.Services.Pipelines.Abstractions;
using Fdw.Services.Pipelines.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferencePipelines.Endpoints;

/// <summary>
/// Endpoint to state one more thing an abstract pipeline will read or write (FDW-8724).
/// Sealed closure of the base class from Fdw.Services.Pipelines.Endpoints.
/// </summary>
[ExcludeFromCodeCoverage]
public class AddPipelineIntendedFlowEndpoint : AddPipelineIntendedFlowEndpointBase
{
    /// <inheritdoc />
    public AddPipelineIntendedFlowEndpoint(
        IPipelineConfigurationProvider provider, IDataSetConfigurationProvider dataSets, ILogger<AddPipelineIntendedFlowEndpoint> logger)
        : base(logger, provider, dataSets)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("Pipelines");
    }
}
