using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Apps.Endpoints;
using Fdw.Services.Connections;
using Fdw.Services.Connections.Abstractions;
using Microsoft.Extensions.Logging;

namespace FdwReferenceApps.Endpoints;

/// <summary>Puts a connection in an app, or takes it out of one (FDW-10001).</summary>
[ExcludeFromCodeCoverage]
public class SetConnectionAppEndpoint : SetMemberAppEndpointBase<IConnectionImplementationConfiguration>
{
    /// <summary>Initializes a new instance of the <see cref="SetConnectionAppEndpoint"/> class.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="members">Reads the connection, and holds its app links.</param>
    public SetConnectionAppEndpoint(ILogger<SetConnectionAppEndpoint> logger, ConnectionConfigurationProvider members)
        : base(logger, members, members)
    {
    }

    /// <inheritdoc />
    protected override string ResourceName => "connections";
}
