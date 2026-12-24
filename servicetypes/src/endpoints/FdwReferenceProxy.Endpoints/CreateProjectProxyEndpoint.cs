using FastEndpoints;
using Microsoft.Extensions.Logging;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceProxy.Endpoints;

/// <summary>Relays the creation of an ETL project to the ETL server.</summary>
public sealed class CreateProjectProxyEndpoint : EtlRelayEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="CreateProjectProxyEndpoint"/> class.</summary>
    /// <param name="jobClients">Gives the client over the connection this host sends pipeline job requests to.</param>
    /// <param name="logger">The logger.</param>
    public CreateProjectProxyEndpoint(IPipelineJobClientProvider jobClients, ILogger<CreateProjectProxyEndpoint> logger)
        : base(jobClients, logger, new EtlRelay(
            Http.POST, "/etl/projects", "projects:write", "projects",
            "Create an ETL project (proxy)",
            "Forwards to the ETL server, which creates a root-level project orchestration node.",
            "EtlProjects"))
    {
    }
}
