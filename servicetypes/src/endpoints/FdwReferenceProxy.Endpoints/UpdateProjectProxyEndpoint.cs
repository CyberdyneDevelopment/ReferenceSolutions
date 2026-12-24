using FastEndpoints;
using Microsoft.Extensions.Logging;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

/// <summary>Relays the update of an ETL project to the ETL server.</summary>
public sealed class UpdateProjectProxyEndpoint : EtlRelayEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="UpdateProjectProxyEndpoint"/> class.</summary>
    /// <param name="jobClients">Gives the client over the connection this host sends pipeline job requests to.</param>
    /// <param name="logger">The logger.</param>
    public UpdateProjectProxyEndpoint(IPipelineJobClientProvider jobClients, ILogger<UpdateProjectProxyEndpoint> logger)
        : base(jobClients, logger, new EtlRelay(
            Http.PATCH, "/etl/projects/{id}", "projects:write", "projects/{id}",
            "Update an ETL project (proxy)",
            "Forwards to the ETL server, which patches fields on an existing project orchestration node.",
            "EtlProjects"))
    {
    }
}
