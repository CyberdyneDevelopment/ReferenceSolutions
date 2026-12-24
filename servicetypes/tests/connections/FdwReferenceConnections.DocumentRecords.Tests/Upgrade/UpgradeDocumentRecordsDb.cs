using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Fdw.Data.MsSql;
using Fdw.Services.Connections.MsSql;
using Fdw.Services.Connections.Sql;
using FdwReferenceConnections.DocumentRecords.Tests.Scenarios;
using FdwReferenceConnections.MsSql;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.DocumentRecords.Tests.Upgrade;

/// <summary>
/// A scratch DocumentRecordsDb of its own, built from the <c>DocumentRecordsDb</c> folder of a databases checkout (FDW-9101): the 1.8.0 files for a database an upgrade script
/// is run on, the files of the version under test for the database its shape is compared with. It is dropped when the scenario ends, so a database a person keeps is never touched.
/// </summary>
/// <remarks>
/// <c>FDW_TEST_MSSQL_CONNECTION</c> and <c>FDW_TEST_DOCUMENTRECORDS_DDL</c> are the ones the stored scenarios read; <c>FDW_TEST_DOCUMENTRECORDS_DDL_1_8_0</c> is the
/// <c>DocumentRecordsDb</c> folder of a databases checkout at 1.8.0. The upgrade script is read from <c>scripts/migrations/FDW-9097.sql</c> beside the first of them.
/// </remarks>
internal sealed class UpgradeDocumentRecordsDb
{
    /// <summary>The environment variable that holds the <c>DocumentRecordsDb</c> folder of a databases checkout at 1.8.0.</summary>
    internal const string Ddl180Variable = "FDW_TEST_DOCUMENTRECORDS_DDL_1_8_0";

    private static readonly Regex GoLine = new(@"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(5));

    private readonly string _master;
    private readonly string _name;
    private readonly string _connectionString;

    private UpgradeDocumentRecordsDb(string server, string name)
    {
        _name = name;
        _master = new SqlConnectionStringBuilder(server) { InitialCatalog = "master", Pooling = false }.ConnectionString;
        _connectionString = new SqlConnectionStringBuilder(server) { InitialCatalog = name, Pooling = false }.ConnectionString;
    }

    /// <summary>Skips the calling scenario visibly when the server login or either databases folder is not set, and otherwise gives them.</summary>
    /// <returns>The server connection string, the folder of the version under test and the folder of 1.8.0.</returns>
    internal static (string Server, string Current, string Release180) Require()
    {
        var server = Environment.GetEnvironmentVariable(ScratchDocumentRecordsDb.ConnectionVariable);
        var current = Environment.GetEnvironmentVariable(ScratchDocumentRecordsDb.DdlVariable);
        var release180 = Environment.GetEnvironmentVariable(Ddl180Variable);
        if (!string.IsNullOrWhiteSpace(server) && !string.IsNullOrWhiteSpace(current) && !string.IsNullOrWhiteSpace(release180))
            return (server, current, release180);

        Assert.Skip($"Set {ScratchDocumentRecordsDb.ConnectionVariable} to a dev SQL Server connection string, {ScratchDocumentRecordsDb.DdlVariable} to the DocumentRecordsDb folder of the databases repository under test and {Ddl180Variable} to the DocumentRecordsDb folder of a databases checkout at 1.8.0 to run the upgrade scenarios of FDW-9097.sql.");
        throw new InvalidOperationException("The scenario was skipped.");
    }

    /// <summary>Gives the path of the upgrade script that sits beside a <c>DocumentRecordsDb</c> folder.</summary>
    /// <param name="documentRecordsDbFolder">The <c>DocumentRecordsDb</c> folder of the databases checkout under test.</param>
    /// <returns>The path of <c>scripts/migrations/FDW-9097.sql</c>.</returns>
    internal static string ScriptPath(string documentRecordsDbFolder) =>
        Path.GetFullPath(Path.Combine(documentRecordsDbFolder, "..", "scripts", "migrations", "FDW-9097.sql"));

    /// <summary>Creates a database and builds it from the tables of a <c>DocumentRecordsDb</c> folder.</summary>
    /// <param name="server">A connection string of a login that can create and drop a database.</param>
    /// <param name="documentRecordsDbFolder">The folder of the files to build from.</param>
    /// <returns>The database, built.</returns>
    internal static async Task<UpgradeDocumentRecordsDb> Build(string server, string documentRecordsDbFolder)
    {
        var database = new UpgradeDocumentRecordsDb(server, $"docup_{Guid.NewGuid():N}"[..20]);
        await Run(database._master, $"CREATE DATABASE [{database._name}] COLLATE {await ScratchDocumentRecordsDb.DeployCollation().ConfigureAwait(false)}").ConfigureAwait(false);
        try
        {
            await database.Exec(await File.ReadAllTextAsync(Path.Combine(documentRecordsDbFolder, "doc", "doc.sql")).ConfigureAwait(false)).ConfigureAwait(false);
            await database.AddTables(documentRecordsDbFolder, onlyMissing: false).ConfigureAwait(false);
        }
        catch
        {
            await database.Drop().ConfigureAwait(false);
            throw;
        }

        return database;
    }

    /// <summary>Builds the connection the document record commands run on, as the login of the server connection string.</summary>
    /// <returns>The DocumentRecord connection over this database.</returns>
    internal MsSqlDocumentRecordConnection Connect() => new(new MsSqlConnection(
        NullLogger<MsSqlConnection>.Instance,
        new MsSqlConnectionConfiguration(),
        _connectionString,
        commandTimeoutSeconds: 30,
        authenticationContextAccessor: null)
    {
        TranslationSettings = new TranslationSettings(50),
        ProbeTimeoutSeconds = 5,
        SessionContextApplyTimeoutSeconds = 5,
        BulkCopySettings = new MsSqlBulkCopySettings(1000, 300, TableLock: false),
    });

    /// <summary>Applies the table files of a folder: every one, or only the ones whose table this database does not have yet (what a publish does for a new table).</summary>
    /// <param name="documentRecordsDbFolder">The folder of the files.</param>
    /// <param name="onlyMissing">True to apply only the files whose table does not exist.</param>
    /// <returns>A task that ends when every table asked for exists.</returns>
    internal async Task AddTables(string documentRecordsDbFolder, bool onlyMissing)
    {
        var pending = new List<string>();
        foreach (var file in Directory.GetFiles(Path.Combine(documentRecordsDbFolder, "doc", "Tables"), "*.sql").Order(StringComparer.Ordinal))
            if (!onlyMissing || await Scalar($"SELECT OBJECT_ID(N'{Path.GetFileNameWithoutExtension(file)}', N'U')").ConfigureAwait(false) is DBNull or null)
                pending.Add(file);

        while (pending.Count > 0)
        {
            var refused = new Dictionary<string, string>(StringComparer.Ordinal);
            var next = new List<string>();
            foreach (var file in pending)
            {
                try
                {
                    await Exec(await File.ReadAllTextAsync(file).ConfigureAwait(false)).ConfigureAwait(false);
                }
                catch (SqlException ex)
                {
                    next.Add(file);
                    refused[Path.GetFileName(file)] = ex.Message;
                }
            }

            // A table that names one not made yet is refused whole and tried again; a pass that makes none more stops with what SQL Server said.
            if (next.Count == pending.Count)
                throw new InvalidOperationException($"The DocumentRecordsDb tables could not be made: {string.Join("; ", refused.Select(pair => $"{pair.Key}: {pair.Value}"))}");

            pending = next;
        }
    }

    /// <summary>Runs batches (lines of <c>GO</c> between them) on one connection and throws what SQL Server raises.</summary>
    /// <param name="sql">The statements.</param>
    /// <returns>A task that ends when every batch has run.</returns>
    internal async Task Exec(string sql)
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync().ConfigureAwait(false);
        foreach (var batch in GoLine.Split(sql).Where(part => !string.IsNullOrWhiteSpace(part)))
        {
            await using var command = new SqlCommand(batch, connection) { CommandTimeout = 120 };
            await command.ExecuteNonQueryAsync().ConfigureAwait(false);
        }
    }

    /// <summary>Runs batches and gives the number of the error SQL Server raised, or null when they ran.</summary>
    /// <param name="sql">The statements.</param>
    /// <returns>The error number, or null.</returns>
    internal async Task<int?> ErrorNumberOf(string sql)
    {
        try
        {
            await Exec(sql).ConfigureAwait(false);
            return null;
        }
        catch (SqlException ex)
        {
            return ex.Number;
        }
    }

    /// <summary>Runs one statement with its values as parameters.</summary>
    /// <param name="sql">The statement.</param>
    /// <param name="values">The parameters, by name with the at sign.</param>
    /// <returns>A task that ends when the statement has run.</returns>
    internal async Task Insert(string sql, params (string Name, object Value)[] values)
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync().ConfigureAwait(false);
        await using var command = new SqlCommand(sql, connection);
        foreach (var (name, value) in values)
            command.Parameters.AddWithValue(name, value);

        await command.ExecuteNonQueryAsync().ConfigureAwait(false);
    }

    /// <summary>Runs one statement and gives the first column of its first row.</summary>
    /// <param name="sql">The statement.</param>
    /// <returns>The value, or null when it answered none.</returns>
    internal async Task<object?> Scalar(string sql)
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync().ConfigureAwait(false);
        await using var command = new SqlCommand(sql, connection);
        return await command.ExecuteScalarAsync().ConfigureAwait(false);
    }

    /// <summary>Runs an upgrade script the way <c>sqlcmd -b -I</c> does: its batches on one connection, what it prints kept, and a stop kept as its refusal.</summary>
    /// <param name="path">The path of the script.</param>
    /// <returns>What the script printed and, when it stopped, why.</returns>
    internal async Task<ScriptRun> RunScript(string path)
    {
        var messages = new List<string>();
        await using var connection = new SqlConnection(_connectionString);
        connection.InfoMessage += (_, e) => messages.Add(e.Message);
        await connection.OpenAsync().ConfigureAwait(false);
        try
        {
            foreach (var batch in GoLine.Split(await File.ReadAllTextAsync(path).ConfigureAwait(false)).Where(part => !string.IsNullOrWhiteSpace(part)))
            {
                await using var command = new SqlCommand(batch, connection) { CommandTimeout = 120 };
                var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
                await using (reader.ConfigureAwait(false))
                {
                    do
                    {
                        while (await reader.ReadAsync().ConfigureAwait(false))
                        {
                        }
                    }
                    while (await reader.NextResultAsync().ConfigureAwait(false));
                }
            }

            return new ScriptRun(messages, null);
        }
        catch (SqlException ex)
        {
            return new ScriptRun(messages, ex.Message);
        }
    }

    /// <summary>Writes down everything a script could change: every column of every doc table and the row count and checksum of every doc table.</summary>
    /// <returns>The lines, in a fixed order.</returns>
    internal async Task<IReadOnlyList<string>> Snapshot()
    {
        var lines = new List<string>();
        var tables = new List<string>();
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync().ConfigureAwait(false);
        await Read(connection, "SELECT t.name FROM sys.tables t WHERE t.schema_id = SCHEMA_ID(N'doc') ORDER BY t.name", reader => tables.Add(reader.GetString(0))).ConfigureAwait(false);
        foreach (var table in tables)
        {
            lines.AddRange(await Shape($"doc.{table}").ConfigureAwait(false));
            await Read(
                connection,
                $"SELECT COUNT(*), CHECKSUM_AGG(BINARY_CHECKSUM(*)) FROM doc.[{table}]",
                reader => lines.Add($"doc.{table} rows {reader.GetInt32(0)} checksum {(reader.IsDBNull(1) ? "none" : reader.GetInt32(1).ToString(CultureInfo.InvariantCulture))}")).ConfigureAwait(false);
        }

        return lines;
    }

    /// <summary>Writes down the columns of a table in their order, and the names of its keys, checks, foreign keys and indexes.</summary>
    /// <param name="table">The table, as <c>doc.Name</c>.</param>
    /// <returns>The lines, in a fixed order.</returns>
    internal async Task<IReadOnlyList<string>> Shape(string table)
    {
        var lines = new List<string>();
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync().ConfigureAwait(false);
        await Read(
            connection,
            $"SELECT c.name, TYPE_NAME(c.user_type_id), c.max_length, c.is_nullable FROM sys.columns c WHERE c.object_id = OBJECT_ID(N'{table}') ORDER BY c.column_id",
            reader => lines.Add($"{table} column {reader.GetString(0)} {reader.GetString(1)}({reader.GetInt16(2)}) {(reader.GetBoolean(3) ? "NULL" : "NOT NULL")}")).ConfigureAwait(false);

        // A default constraint is named by SQL Server and differs between databases; every other constraint and index is named in the table's file.
        var names = new List<string>();
        await Read(
            connection,
            $"SELECT o.name FROM sys.objects o WHERE o.parent_object_id = OBJECT_ID(N'{table}') AND o.type IN ('C', 'UQ', 'F', 'PK') UNION ALL SELECT i.name FROM sys.indexes i WHERE i.object_id = OBJECT_ID(N'{table}') AND i.name IS NOT NULL",
            reader => names.Add($"{table} constraint or index {reader.GetString(0)}")).ConfigureAwait(false);
        lines.AddRange(names.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));
        return lines;
    }

    /// <summary>Drops the database.</summary>
    /// <returns>A task that ends when the database is gone.</returns>
    internal Task Drop() =>
        Run(_master, $"IF DB_ID(N'{_name}') IS NOT NULL BEGIN ALTER DATABASE [{_name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_name}]; END");

    private static async Task Read(SqlConnection connection, string sql, Action<SqlDataReader> each)
    {
        await using var command = new SqlCommand(sql, connection);
        var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
        await using (reader.ConfigureAwait(false))
        {
            while (await reader.ReadAsync().ConfigureAwait(false))
                each(reader);
        }
    }

    private static async Task Run(string connectionString, string sql)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync().ConfigureAwait(false);
        await using var command = new SqlCommand(sql, connection) { CommandTimeout = 120 };
        await command.ExecuteNonQueryAsync().ConfigureAwait(false);
    }
}
