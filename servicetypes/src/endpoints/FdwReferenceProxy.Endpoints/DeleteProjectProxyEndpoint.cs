using FastEndpoints;
using Microsoft.Extensions.Logging;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

/// <summary>Relays the delete of an ETL project to the ETL server.</summary>
public sealed class DeleteProjectProxyEndpoint : EtlRelayEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="DeleteProjectProxyEndpoint"/> class.</summary>
    /// <param name="jobClients">Gives the client over the connection this host sends pipeline job requests to.</param>
    /// <param name="logger">The logger.</param>
    public DeleteProjectProxyEndpoint(IPipelineJobClientProvider jobClients, ILogger<DeleteProjectProxyEndpoint> logger)
        : base(jobClients, logger, new EtlRelay(
            Http.DELETE, "/etl/projects/{id}", "projects:write", "projects/{id}",
            "Delete an ETL project (proxy)",
            "Forwards to the ETL server, which soft-deletes the project orchestration node.",
            "EtlProjects"))
    {
    }
}
