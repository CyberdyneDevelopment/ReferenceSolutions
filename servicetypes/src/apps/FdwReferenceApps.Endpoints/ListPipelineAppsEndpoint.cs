using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Apps.Endpoints;
using Fdw.Services.Pipelines;
using Fdw.Services.Pipelines.Abstractions;
using Microsoft.Extensions.Logging;

namespace FdwReferenceApps.Endpoints;

/// <summary>Lists the apps a pipeline is in (FDW-10001).</summary>
[ExcludeFromCodeCoverage]
public class ListPipelineAppsEndpoint : ListMemberAppsEndpointBase<IPipelineImplementationConfiguration>
{
    /// <summary>Initializes a new instance of the <see cref="ListPipelineAppsEndpoint"/> class.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="members">Reads the pipeline, and holds its app links.</param>
    public ListPipelineAppsEndpoint(ILogger<ListPipelineAppsEndpoint> logger, PipelineServiceConfigurationProvider members)
        : base(logger, members, members)
    {
    }

    /// <inheritdoc />
    protected override string ResourceName => "pipelines";
}
