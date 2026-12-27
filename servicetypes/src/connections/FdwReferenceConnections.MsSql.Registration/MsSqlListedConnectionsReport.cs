using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Services.Abstractions;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Connections.Abstractions;
using FdwReferenceConnections.MsSql.Logging;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FdwReferenceConnections.MsSql;

/// <summary>Reports at start each listed Id that no connection has (FDW-10829).</summary>
internal sealed class MsSqlListedConnectionsReport : BackgroundService
{
    private readonly IReadOnlyList<Guid> _listed;
    private readonly IConnectionConfigurationProvider _connections;
    private readonly IAuthenticationContextAccessor _accessor;
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="MsSqlListedConnectionsReport"/> class.</summary>
    public MsSqlListedConnectionsReport(
        IReadOnlyList<Guid> listed, IConnectionConfigurationProvider connections, IAuthenticationContextAccessor accessor, ILogger logger)
    {
        _listed = listed;
        _connections = connections;
        _accessor = accessor;
        _logger = logger;
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var system = new SystemAuthenticationContextScope(_accessor);
        foreach (var id in _listed)
        {
            var read = await _connections.Get(id, ConfigurationLevels.RecordOnly, ConfigurationReadOptions.WithoutFilledMembers, stoppingToken).ConfigureAwait(false);
            if (read.IsFailure || read.Value is null)
                MsSqlSessionLogger.ListedConnectionNotRead(_logger, id, read.CurrentMessage ?? string.Empty);
        }
    }
}
