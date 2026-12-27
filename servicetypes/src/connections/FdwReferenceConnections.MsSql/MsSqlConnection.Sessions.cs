using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Results;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Connections.MsSql;
using FdwReferenceConnections.MsSql.Logging;
using Microsoft.Data.SqlClient;

namespace FdwReferenceConnections.MsSql;

/// <summary>Opens the sessions of a SQL Server connection, each kept in the connection's own database when the connection is for general use (FDW-10829).</summary>
public sealed partial class MsSqlConnection : ISessionLimitedConnection
{
    // SQL Server's error number for a principal that cannot be impersonated.
    private const int CannotActAsUserErrorNumber = 15517;

    private Func<CancellationToken, Task<IGenericResult<IReadOnlyList<IConnectionImplementationConfiguration>>>>? _platformConnections;

    /// <summary>Gets the host's decisions about limited sessions. Without them every session is checked and no connection is listed.</summary>
    internal MsSqlSessionLimits? SessionLimits { get; init; }

    /// <summary>Gets whether this connection keeps its sessions in its own database.</summary>
    internal bool KeepsSessions => _platformConnections is not null;

    /// <inheritdoc />
    public void KeepSessionsInOwnDatabase(
        Func<CancellationToken, Task<IGenericResult<IReadOnlyList<IConnectionImplementationConfiguration>>>> platformConnections)
        => _platformConnections = platformConnections;

    /// <inheritdoc />
    // Explicit, so callers in other assemblies (the data vault) reach it through IPooledConnectionSource alone.
    async Task<IGenericResult<IPooledSession>> IPooledConnectionSource.OpenSession(CancellationToken cancellationToken)
    {
        var opened = await OpenSession(cancellationToken).ConfigureAwait(false);
        return opened.IsSuccess && opened.Value is { } session
            ? GenericResult<IPooledSession>.Success(session)
            : opened.ToNewResult<IPooledSession>();
    }

    /// <summary>Opens a session. The caller disposes it.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The session, or the coded refusal. An error of the server is thrown to the caller, which reports it as its own command's.</returns>
    internal async Task<IGenericResult<MsSqlSession>> OpenSession(CancellationToken cancellationToken = default)
    {
        var sqlConnection = CreatePooledConnection();
        try
        {
            await sqlConnection.OpenAsync(cancellationToken).ConfigureAwait(false);
            if (_platformConnections is not { } platformConnections)
                return GenericResult<MsSqlSession>.Success(MsSqlSession.Unlimited(sqlConnection, SessionContextApplyTimeoutSeconds, _logger));

            var limited = await IsLimited(sqlConnection, platformConnections, cancellationToken).ConfigureAwait(false);
            if (limited.IsFailure)
            {
                await sqlConnection.DisposeAsync().ConfigureAwait(false);
                return limited.ToNewResult<MsSqlSession>();
            }

            return GenericResult<MsSqlSession>.Success(limited.Value
                ? await MsSqlSession.Limited(sqlConnection, SessionContextApplyTimeoutSeconds, _logger, cancellationToken).ConfigureAwait(false)
                : MsSqlSession.Unlimited(sqlConnection, SessionContextApplyTimeoutSeconds, _logger));
        }
        catch (SqlException ex) when (ex.Number == CannotActAsUserErrorNumber)
        {
            await sqlConnection.DisposeAsync().ConfigureAwait(false);
            return GenericResult<MsSqlSession>.Failure(MsSqlSessionLogger.UserNotLimited(_logger, ex, Configuration.Name, Configuration.Database));
        }
        catch
        {
            await sqlConnection.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    // A login that reaches its own database alone is not limited, and neither is a listed connection that reaches no database of the platform.
    private async Task<IGenericResult<bool>> IsLimited(
        SqlConnection sqlConnection,
        Func<CancellationToken, Task<IGenericResult<IReadOnlyList<IConnectionImplementationConfiguration>>>> platformConnections,
        CancellationToken cancellationToken)
    {
        if (SessionLimits?.Kept(Configuration.Id, _connectionString) is { } kept)
            return GenericResult<bool>.Success(kept);

        var reach = await MsSqlSessionReach.Read(sqlConnection, SessionContextApplyTimeoutSeconds, cancellationToken).ConfigureAwait(false);
        var limited = reach.ReachesOut;
        if (limited && SessionLimits is { } limits && limits.IsListed(Configuration.Id))
        {
            var platform = await ReachesPlatform(reach, sqlConnection, platformConnections, cancellationToken).ConfigureAwait(false);
            if (platform.IsFailure)
                return platform;

            limited = platform.Value;
        }

        // Not kept, so the connection is checked again once the database or its login is put right.
        if (limited && reach.Trustworthy)
            return GenericResult<bool>.Failure(MsSqlSessionLogger.TrustworthyRefused(_logger, Configuration.Name, Configuration.Database));

        if (limited)
        {
            var openable = await MsSqlSessionReach.OpenableOtherDatabase(sqlConnection, SessionContextApplyTimeoutSeconds, cancellationToken).ConfigureAwait(false);
            if (!openable.CanList)
                return GenericResult<bool>.Failure(MsSqlSessionLogger.DatabasesNotListed(_logger, Configuration.Name, Configuration.Database));
            if (openable.Openable is { } other)
                return GenericResult<bool>.Failure(MsSqlSessionLogger.GuestReachRefused(_logger, Configuration.Name, Configuration.Database, other));
        }

        MsSqlSessionLogger.ReachRead(_logger, Configuration.Name, limited);
        SessionLimits?.Keep(Configuration.Id, _connectionString, limited);
        return GenericResult<bool>.Success(limited);
    }

    private async Task<IGenericResult<bool>> ReachesPlatform(
        MsSqlSessionReach reach,
        SqlConnection sqlConnection,
        Func<CancellationToken, Task<IGenericResult<IReadOnlyList<IConnectionImplementationConfiguration>>>> platformConnections,
        CancellationToken cancellationToken)
    {
        var read = await platformConnections(cancellationToken).ConfigureAwait(false);
        if (read.IsFailure || read.Value is not { } platform)
            return read.ToNewResult<bool>();

        // By the database's name on this server: one server answers to several names, so the platform's server name proves nothing.
        foreach (var database in platform.OfType<MsSqlConnectionConfiguration>().Select(held => held.Database).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (await reach.Reaches(database, sqlConnection, SessionContextApplyTimeoutSeconds, cancellationToken).ConfigureAwait(false))
            {
                MsSqlSessionLogger.ListedReachesPlatform(_logger, Configuration.Name, Configuration.Id, database);
                return GenericResult<bool>.Success(true);
            }
        }

        return GenericResult<bool>.Success(false);
    }
}
