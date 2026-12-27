using System;
using System.Data;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Services.Connections.Abstractions;
using FdwReferenceConnections.MsSql.Logging;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;

namespace FdwReferenceConnections.MsSql;

/// <summary>An open session of a SQL Server connection, limited to its own database or not (FDW-10829). Disposing it gives the session back to the pool.</summary>
/// <remarks>
/// A limited session acts as its own database user, which SQL Server trusts in that database alone. The cookie that ends the limit is kept here and never on
/// the server where a statement could read it. A session whose limit does not end is discarded and never used again.
/// </remarks>
internal sealed class MsSqlSession : IPooledSession, IDisposable
{
    // A batch of its own without parameters: a cookie is refused inside sp_executesql.
    private const string LimitText =
        "DECLARE @user sysname = USER_NAME(), @cookie varbinary(8000); EXECUTE AS USER = @user WITH COOKIE INTO @cookie; SELECT @cookie;";

    private readonly byte[]? _cookie;
    private readonly int _timeoutSeconds;
    private readonly ILogger _logger;
    private bool _disposed;

    private MsSqlSession(SqlConnection connection, byte[]? cookie, int timeoutSeconds, ILogger logger)
    {
        Connection = connection;
        _cookie = cookie;
        _timeoutSeconds = timeoutSeconds;
        _logger = logger;
    }

    /// <summary>Gets the open connection.</summary>
    public SqlConnection Connection { get; }

    /// <summary>Gets whether the session is limited to its own database.</summary>
    public bool IsLimited => _cookie is not null;

    DbConnection IPooledSession.Connection => Connection;

    /// <summary>Takes an open connection as a session with no limit.</summary>
    internal static MsSqlSession Unlimited(SqlConnection connection, int timeoutSeconds, ILogger logger) => new(connection, null, timeoutSeconds, logger);

    /// <summary>Limits an open connection to its own database.</summary>
    internal static async Task<MsSqlSession> Limited(SqlConnection connection, int timeoutSeconds, ILogger logger, CancellationToken cancellationToken)
    {
        try
        {
            var command = new SqlCommand(LimitText, connection) { CommandTimeout = timeoutSeconds };
            await using (command.ConfigureAwait(false))
            {
                return await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) is byte[] cookie
                    ? new MsSqlSession(connection, cookie, timeoutSeconds, logger)
                    : throw new InvalidOperationException("SQL Server returned no cookie for the limited session.");
            }
        }
        catch
        {
            // The server may have set the limit before the failure or the cancel reached it, and nobody holds the cookie.
            SqlConnection.ClearPool(connection);
            throw;
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_cookie is { } cookie && Connection.State == ConnectionState.Open)
        {
            try
            {
                using var command = Release(cookie);
                command.ExecuteNonQuery();
            }
            catch (Exception ex)
            {
                Discard(ex);
            }
        }

        Connection.Dispose();
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        if (_cookie is { } cookie && Connection.State == ConnectionState.Open)
        {
            try
            {
                var command = Release(cookie);
                await using (command.ConfigureAwait(false))
                {
                    await command.ExecuteNonQueryAsync().ConfigureAwait(false);
                }
            }
            catch (Exception ex)
            {
                Discard(ex);
            }
        }

        await Connection.DisposeAsync().ConfigureAwait(false);
    }

    private SqlCommand Release(byte[] cookie)
        => new($"DECLARE @cookie varbinary(8000) = 0x{Convert.ToHexString(cookie)}; REVERT WITH COOKIE = @cookie;", Connection) { CommandTimeout = _timeoutSeconds };

    private void Discard(Exception exception)
    {
        MsSqlSessionLogger.SessionDiscarded(_logger, exception, Connection.Database);
        SqlConnection.ClearPool(Connection);
    }
}
