using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Apps.Endpoints;
using Fdw.Services.Pipelines;
using Fdw.Services.Pipelines.Abstractions;
using Microsoft.Extensions.Logging;

namespace FdwReferenceApps.Endpoints;

/// <summary>Puts a pipeline in an app, or takes it out of one (FDW-10001).</summary>
[ExcludeFromCodeCoverage]
public class SetPipelineAppEndpoint : SetMemberAppEndpointBase<IPipelineImplementationConfiguration>
{
    /// <summary>Initializes a new instance of the <see cref="SetPipelineAppEndpoint"/> class.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="members">Reads the pipeline, and holds its app links.</param>
    public SetPipelineAppEndpoint(ILogger<SetPipelineAppEndpoint> logger, PipelineServiceConfigurationProvider members)
        : base(logger, members, members)
    {
    }

    /// <inheritdoc />
    protected override string ResourceName => "pipelines";
}
