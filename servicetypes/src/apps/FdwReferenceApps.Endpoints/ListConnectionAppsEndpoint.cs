using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Apps.Endpoints;
using Fdw.Services.Connections;
using Fdw.Services.Connections.Abstractions;
using Microsoft.Extensions.Logging;

namespace FdwReferenceApps.Endpoints;

/// <summary>Lists the apps a connection is in (FDW-10001).</summary>
[ExcludeFromCodeCoverage]
public class ListConnectionAppsEndpoint : ListMemberAppsEndpointBase<IConnectionImplementationConfiguration>
{
    /// <summary>Initializes a new instance of the <see cref="ListConnectionAppsEndpoint"/> class.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="members">Reads the connection, and holds its app links.</param>
    public ListConnectionAppsEndpoint(ILogger<ListConnectionAppsEndpoint> logger, ConnectionConfigurationProvider members)
        : base(logger, members, members)
    {
    }

    /// <inheritdoc />
    protected override string ResourceName => "connections";
}
