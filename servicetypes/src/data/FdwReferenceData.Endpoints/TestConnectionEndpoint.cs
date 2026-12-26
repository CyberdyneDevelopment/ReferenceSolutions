using System.Diagnostics.CodeAnalysis;

using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Connections;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Connections.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceConnections.Endpoints;

/// <summary>
/// Concrete endpoint to test connectivity to a configured connection.
/// Uses the base implementation which tests via IGenericConnection.TestConnection()
/// and queues the result for conn.ConnectionHealthCheck on the host's buffered <see cref="IConnectionHealthRecords"/> writer (FDW-9639),
/// under the caller's tenant read through <see cref="IAuthenticationContextAccessor"/>.
/// </summary>
[ExcludeFromCodeCoverage]
public class TestConnectionEndpoint : TestConnectionEndpointBase
{
    /// <inheritdoc />
    public TestConnectionEndpoint(
        IAdministeredConnectionProvider connectionProvider,
        IConnectionConfigurationProvider provider,
        IConnectionHealthRecords healthRecords,
        IAuthenticationContextAccessor accessor,
        ILogger<TestConnectionEndpoint> logger)
        : base(connectionProvider, provider, healthRecords, accessor, logger)
    {
    }

    /// <inheritdoc />
    public override void Configure()
    {
        base.Configure();
        Tags("Connections");
#if DEVELOP
        AllowAnonymous();
#endif
    }
}
