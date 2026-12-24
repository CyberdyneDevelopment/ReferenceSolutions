using FastEndpoints;
using Microsoft.Extensions.Logging;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

/// <summary>Relays one ETL project to the ETL server.</summary>
public sealed class GetProjectProxyEndpoint : EtlRelayEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="GetProjectProxyEndpoint"/> class.</summary>
    /// <param name="jobClients">Gives the client over the connection this host sends pipeline job requests to.</param>
    /// <param name="logger">The logger.</param>
    public GetProjectProxyEndpoint(IPipelineJobClientProvider jobClients, ILogger<GetProjectProxyEndpoint> logger)
        : base(jobClients, logger, new EtlRelay(
            Http.GET, "/etl/projects/{id}", "projects:read", "projects/{id}",
            "Get an ETL project by ID (proxy)",
            "Forwards to the ETL server, which returns the full project tree (stages, steps, pipelines).",
            "EtlProjects"))
    {
    }
}
