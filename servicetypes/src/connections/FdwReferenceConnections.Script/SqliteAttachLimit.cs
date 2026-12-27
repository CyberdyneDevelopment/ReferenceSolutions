using System;
using SQLitePCL;

namespace FdwReferenceConnections.Script;

/// <summary>Lets an open SQLite connection attach no other file, until it is disposed (FDW-10829). It stops ATTACH and VACUUM INTO.</summary>
/// <remarks>The limit is put back because the driver pools the connection.</remarks>
internal sealed class SqliteAttachLimit : IDisposable
{
    // SQLITE_LIMIT_ATTACHED of sqlite3.h.
    private const int AttachedLimit = 7;

    private readonly Microsoft.Data.Sqlite.SqliteConnection _connection;
    private readonly int _before;
    private bool _disposed;

    /// <summary>Initializes a new instance of the <see cref="SqliteAttachLimit"/> class.</summary>
    /// <param name="connection">The open connection.</param>
    public SqliteAttachLimit(Microsoft.Data.Sqlite.SqliteConnection connection)
    {
        _connection = connection;
        _before = raw.sqlite3_limit(connection.Handle, AttachedLimit, 0);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_connection.Handle is { } handle)
            _ = raw.sqlite3_limit(handle, AttachedLimit, _before);
    }
}
