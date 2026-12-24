using Microsoft.Extensions.Logging;
using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Connections;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Connections.Endpoints;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Tags;

namespace FdwReferenceConnections.Endpoints;

/// <summary>
/// Closure for the list connections endpoint.
/// </summary>
[ExcludeFromCodeCoverage]
public class ListConnectionsEndpoint : ListConnectionsEndpointBase
{
    /// <inheritdoc />
    public ListConnectionsEndpoint(
        IDomainMemberPageProvider<IConnectionImplementationConfiguration> connections,
        IConnectionDisabledStates states,
        ILogger<ListConnectionsEndpoint> logger,
        ITagService? tags = null)
        : base(logger, connections, states, tags) {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("Connections");
    }
}
