using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Connections;
using Fdw.Operations;
using Fdw.Services.Data;
using Fdw.Services.Workspaces;
using Fdw.Services.Workspaces.Endpoints;
using Fdw.Services.Pipelines;
using Fdw.Services.Scheduling;
using Fdw.Data.DataSets.Abstractions;
using Microsoft.Extensions.Logging;

namespace FdwReferenceWorkspaces.Endpoints;

/// <summary>Concrete endpoint to count what the map holds, per kind, without reading any of it (FDW-1195).</summary>
/// <remarks>
/// Behaviour lives entirely in the base. This exists so the endpoint has a declared type for its
/// <c>[TypeOption]</c> to name — auto-discovery is off, so a base with no declared concrete
/// compiles and returns 404.
/// </remarks>
[ExcludeFromCodeCoverage]
public sealed class GetMapSummaryEndpoint : GetMapSummaryEndpointBase
{
    /// <inheritdoc />
    public GetMapSummaryEndpoint(
        ILogger<GetMapSummaryEndpointBase> logger,
        IDataSetConfigurationProvider dataSets,
        IDataStoreConfigurationProvider dataStores,
        PipelineServiceConfigurationProvider pipelines,
        IWorkspaceConfigurationProvider workspaces,
        IWorkspaceAccessPolicy access,
        ConnectionConfigurationProvider connections,
        EvaluationConfigurationProvider evaluations,
        ScheduleConfigurationProvider schedules)
        : base(logger, dataSets, dataStores, pipelines, workspaces, access, connections, evaluations, schedules)
    {
    }
}
