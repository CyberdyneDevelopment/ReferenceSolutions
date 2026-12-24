using FastEndpoints;
using Microsoft.Extensions.Logging;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

/// <summary>Relays the list of ETL projects to the ETL server.</summary>
public sealed class ListProjectsProxyEndpoint : EtlRelayEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="ListProjectsProxyEndpoint"/> class.</summary>
    /// <param name="jobClients">Gives the client over the connection this host sends pipeline job requests to.</param>
    /// <param name="logger">The logger.</param>
    public ListProjectsProxyEndpoint(IPipelineJobClientProvider jobClients, ILogger<ListProjectsProxyEndpoint> logger)
        : base(jobClients, logger, new EtlRelay(
            Http.GET, "/etl/projects", "projects:read", "projects",
            "List ETL projects (proxy)",
            "Forwards to the ETL server, which owns projects: every project-type orchestration node.",
            "EtlProjects"))
    {
    }
}
