using System;
using Fdw.MessageLogging;
using Fdw.Messages;
using Microsoft.Extensions.Logging;

namespace FdwReferenceConnections.MsSql.Logging;

/// <summary>MessageLogging for sessions limited to their own database (FDW-10829).</summary>
[MessageLoggingTypeCode("MSSQL")]
public static partial class MsSqlSessionLogger
{
    /// <summary>The database is TRUSTWORTHY, so a limit to it does not hold.</summary>
    [MessageLogging(EventId = 100830, Level = LogLevel.Error,
        Message = "Connection '{connectionName}' is refused: its login reaches other databases, and its own database '{database}' is TRUSTWORTHY, so its sessions cannot be kept in that database. Give the connection a login that reaches this database alone, or set TRUSTWORTHY OFF",
        ClientMessage = "Connection '{connectionName}' is refused: its login reaches other databases, and its own database is TRUSTWORTHY. Give the connection a login that reaches this database alone, or set TRUSTWORTHY OFF")]
    public static partial IGenericMessage TrustworthyRefused(ILogger logger, string connectionName, string database);

    /// <summary>A database that lets guest connect stays open to the limited session, so a limit to the own database does not hold.</summary>
    [MessageLogging(EventId = 100839, Level = LogLevel.Error,
        Message = "Connection '{connectionName}' is refused: its login reaches other databases, and its limited session can still open database '{openableDatabase}' because that database lets guest connect, so its sessions cannot be kept in '{database}'. REVOKE CONNECT FROM guest in '{openableDatabase}', or give the connection a login and server of its own",
        ClientMessage = "Connection '{connectionName}' is refused: its login reaches other databases, and its limited session can still open another database that lets guest connect. Revoke CONNECT from guest in that database, or give the connection a login and server of its own")]
    public static partial IGenericMessage GuestReachRefused(ILogger logger, string connectionName, string database, string openableDatabase);

    /// <summary>The login may not list the server's databases, so a database open to guest cannot be ruled out.</summary>
    [MessageLogging(EventId = 100840, Level = LogLevel.Error,
        Message = "Connection '{connectionName}' is refused: its login may not list the server's databases (it holds no VIEW ANY DATABASE), so a database open to guest cannot be ruled out and its sessions cannot be kept in '{database}'. Grant the login VIEW ANY DATABASE so the databases can be checked, or list the connection's Id in MsSql:ConnectionsThatMayReachOtherDatabases",
        ClientMessage = "Connection '{connectionName}' is refused: its login may not list the server's databases, so a database open to guest cannot be ruled out. Grant the login VIEW ANY DATABASE, or list the connection's Id in MsSql:ConnectionsThatMayReachOtherDatabases")]
    public static partial IGenericMessage DatabasesNotListed(ILogger logger, string connectionName, string database);

    /// <summary>The login has no database user of its own, so its sessions cannot be limited.</summary>
    [MessageLogging(EventId = 100831, Level = LogLevel.Error,
        Message = "Connection '{connectionName}' is refused: its login reaches other databases and has no user of its own in database '{database}' (a login known through a Windows group has none), so its sessions cannot be kept in that database. Create a login and a user for this connection",
        ClientMessage = "Connection '{connectionName}' is refused: its login reaches other databases and has no user of its own in the connection's database. Create a login and a user for this connection")]
    public static partial IGenericMessage UserNotLimited(ILogger logger, Exception exception, string connectionName, string database);

    /// <summary>A listed connection reaches a database of the platform, so the list does not apply to it.</summary>
    [MessageLogging(EventId = 100832, Level = LogLevel.Error,
        Message = "Connection '{connectionName}' ({connectionId}) is in MsSql:ConnectionsThatMayReachOtherDatabases, and its login reaches '{database}', a database the platform keeps its own rows in, so its sessions stay in their own database. Give the connection a login that does not reach '{database}'")]
    public static partial IGenericMessage ListedReachesPlatform(ILogger logger, string connectionName, Guid connectionId, string database);

    /// <summary>A script was sent to a connection whose sessions are not limited.</summary>
    [MessageLogging(EventId = 100833, Level = LogLevel.Error,
        Message = "Connection '{connectionName}' takes no scripts: it was opened for the platform and does not keep a script inside its own database",
        ClientMessage = "Connection '{connectionName}' takes no scripts: it does not keep a script inside its own database")]
    public static partial IGenericMessage ScriptsNotLimited(ILogger logger, string connectionName);

    /// <summary>The list holds a text that is not an Id.</summary>
    [MessageLogging(EventId = 60834, Level = LogLevel.Critical,
        Message = "MsSql:ConnectionsThatMayReachOtherDatabases holds '{text}', which is not the Id of a connection; the host does not start")]
    public static partial IGenericMessage ListedIdNotAnId(ILogger logger, string text);

    /// <summary>The connection type declares no list.</summary>
    [MessageLogging(EventId = 60835, Level = LogLevel.Critical,
        Message = "The MsSql connection type declares no list of Ids for ConnectionsThatMayReachOtherDatabases; an override of it is an IReadOnlyList<Guid>")]
    public static partial IGenericMessage ListNotDeclared(ILogger logger);

    /// <summary>The list holds an Id that no connection was read with.</summary>
    [MessageLogging(EventId = 60836, Level = LogLevel.Error,
        Message = "MsSql:ConnectionsThatMayReachOtherDatabases holds {connectionId}, and no connection was read with that Id: {reason}")]
    public static partial IGenericMessage ListedConnectionNotRead(ILogger logger, Guid connectionId, string reason);

    /// <summary>A session's limit did not end, so the session was discarded.</summary>
    [MessageLogging(EventId = 10837, Level = LogLevel.Warning,
        Message = "The limit of a session in database '{database}' did not end, so the session and its pool were discarded")]
    public static partial IGenericMessage SessionDiscarded(ILogger logger, Exception exception, string database);

    /// <summary>The reach of a connection's login was read.</summary>
    [MessageLogging(EventId = 10838, Level = LogLevel.Debug,
        Message = "The login of connection '{connectionName}' was checked; its sessions are kept in their own database: {limited}")]
    public static partial IGenericMessage ReachRead(ILogger logger, string connectionName, bool limited);
}
