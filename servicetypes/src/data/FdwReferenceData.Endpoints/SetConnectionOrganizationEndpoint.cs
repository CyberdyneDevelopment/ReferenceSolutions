using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Connections;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Connections.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceConnections.Endpoints;

/// <summary>
/// Gives a connection to an organization, or to its tenant as a whole (FDW-10001).
/// </summary>
[ExcludeFromCodeCoverage]
public class SetConnectionOrganizationEndpoint : SetConnectionOrganizationEndpointBase
{
    /// <inheritdoc />
    public SetConnectionOrganizationEndpoint(
        IConnectionConfigurationProvider connections,
        IConnectionTenants tenants,
        ConnectionOwner owner,
        ISystemRoleConfiguration systemRoles,
        ILogger<SetConnectionOrganizationEndpointBase> logger)
        : base(connections, tenants, owner, systemRoles, logger)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint() => Tags("Connections");
}
