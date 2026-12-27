using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Data.MsSql;
using Fdw.Services.Connections.MsSql;
using Fdw.Services.Connections.Sql;
using FdwReferenceConnections.MsSql;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.DocumentRecords.Tests.Scenarios;

/// <summary>
/// A scratch database that holds the DocumentRecordsDb tables as the databases repository declares them (FDW-9096), for the scenarios that
/// run the DocumentRecord connection on a real SQL Server. It is made once for the run and dropped at its end; every scenario uses its own
/// tenant and organization, so none reads what another wrote.
/// </summary>
/// <remarks>
/// <c>FDW_TEST_MSSQL_CONNECTION</c> is a dev SQL Server connection string whose login may create and drop a database; <c>FDW_TEST_DOCUMENTRECORDS_DDL</c>
/// is the <c>DocumentRecordsDb</c> folder of the databases repository (it holds <c>doc/doc.sql</c> and <c>doc/Tables/*.sql</c>). The scenarios
/// say they are skipped when either is not set, which a round reads in its count: nothing in them passes without a database.
/// </remarks>
internal static class ScratchDocumentRecordsDb
{
    internal const string ConnectionVariable = "FDW_TEST_MSSQL_CONNECTION";
    internal const string DdlVariable = "FDW_TEST_DOCUMENTRECORDS_DDL";

    internal static readonly string? ServerConnection = Environment.GetEnvironmentVariable(ConnectionVariable);
    internal static readonly string? DdlFolder = Environment.GetEnvironmentVariable(DdlVariable);
    private static readonly string Database = $"docrec_{Guid.NewGuid():N}"[..20];

    private static readonly Regex CollationLine = new(@"^COLLATION=(?<name>[A-Za-z0-9_]+)\s*$", RegexOptions.Multiline | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(5));

    internal static bool Configured => !string.IsNullOrWhiteSpace(ServerConnection) && !string.IsNullOrWhiteSpace(DdlFolder);

    internal static void Require()
    {
        if (!Configured)
            Assert.Skip($"Set {ConnectionVariable} to a dev SQL Server connection string and {DdlVariable} to the DocumentRecordsDb folder of the databases repository to run the DocumentRecord scenarios on a real SQL Server.");
    }

    internal static MsSqlDocumentRecordConnection Connect() =>
        new(new MsSqlConnection(
            NullLogger<MsSqlConnection>.Instance,
            new MsSqlConnectionConfiguration(),
            ScratchConnectionString(),
            commandTimeoutSeconds: 30,
            authenticationContextAccessor: null)
        {
            TranslationSettings = new TranslationSettings(50),
            ProbeTimeoutSeconds = 5,
            SessionContextApplyTimeoutSeconds = 5,
            BulkCopySettings = new MsSqlBulkCopySettings(1000, 300, TableLock: false),
        });

    /// <summary>
    /// Reads the collation the deploy gives DocumentRecordsDb: the <c>COLLATION=</c> line of the <c>deploy.sh</c> that sits in the <c>DocumentRecordsDb</c> folder under test. The DDL's
    /// unique codes and comparisons rely on it being case-insensitive, so a scratch database made with the server's default would not test what production runs. It is read from
    /// the deploy itself, not copied here, and every scenario set that creates a database (this one and the upgrade scenarios) asks this.
    /// </summary>
    /// <returns>The collation name.</returns>
    /// <exception cref="InvalidOperationException">The folder is not set, or its deploy.sh states no collation: nothing is assumed.</exception>
    internal static async Task<string> DeployCollation()
    {
        var script = Path.Combine(DdlFolder ?? throw new InvalidOperationException($"{DdlVariable} is not set."), "deploy.sh");
        var found = CollationLine.Match(await File.ReadAllTextAsync(script).ConfigureAwait(false));
        return found.Success
            ? found.Groups["name"].Value
            : throw new InvalidOperationException($"{script} has no COLLATION= line, so the collation the deploy gives DocumentRecordsDb is not known.");
    }

    internal static async Task Create()
    {
        if (!Configured)
            return;

        await Run(ServerConnection!, $"CREATE DATABASE [{Database}] COLLATE {await DeployCollation().ConfigureAwait(false)}").ConfigureAwait(false);
        var scratch = ScratchConnectionString();
        var ddl = Path.Combine(DdlFolder!, "doc");
        foreach (var batch in Batches(await File.ReadAllTextAsync(Path.Combine(ddl, "doc.sql")).ConfigureAwait(false)))
            await Run(scratch, batch).ConfigureAwait(false);

        // A table that references one not made yet is refused whole, so the files are tried again until a pass makes none more.
        var pending = Directory.GetFiles(Path.Combine(ddl, "Tables"), "*.sql").Order().ToList();
        var refused = new Dictionary<string, string>();
        while (pending.Count > 0)
        {
            var next = new List<string>();
            refused.Clear();
            foreach (var file in pending)
            {
                try
                {
                    foreach (var batch in Batches(await File.ReadAllTextAsync(file).ConfigureAwait(false)))
                        await Run(scratch, batch).ConfigureAwait(false);
                }
                catch (SqlException ex)
                {
                    next.Add(file);
                    refused[Path.GetFileName(file)] = ex.Message;
                }
            }

            if (next.Count == pending.Count)
                throw new InvalidOperationException($"The DocumentRecordsDb tables could not be made: {string.Join("; ", refused.Select(pair => $"{pair.Key}: {pair.Value}"))}");

            pending = next;
        }
    }

    internal static async Task Drop()
    {
        if (!Configured)
            return;

        await Run(ServerConnection!, $"ALTER DATABASE [{Database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{Database}];").ConfigureAwait(false);
    }

    /// <summary>Runs statements on the scratch database, for the setup and the checks of a scenario.</summary>
    internal static Task Exec(string sql) => Run(ScratchConnectionString(), sql);

    /// <summary>Has SQL Server make an id, as the seeds do for a default workspace.</summary>
    /// <returns>The id.</returns>
    internal static async Task<Guid> NewDatabaseId()
    {
        await using var connection = new SqlConnection(ScratchConnectionString());
        await connection.OpenAsync(CancellationToken.None).ConfigureAwait(false);
        await using var command = new SqlCommand("SELECT NEWID()", connection);
        return await command.ExecuteScalarAsync(CancellationToken.None).ConfigureAwait(false) is Guid id
            ? id
            : throw new InvalidOperationException("SQL Server answered no id.");
    }

    private static string ScratchConnectionString() =>
        new SqlConnectionStringBuilder(ServerConnection) { InitialCatalog = Database, Pooling = false }.ConnectionString;

    internal static IEnumerable<string> Batches(string script) =>
        Regex.Split(script, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)
            .Where(batch => !string.IsNullOrWhiteSpace(batch));

    internal static async Task Run(string connectionString, string sql)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(CancellationToken.None).ConfigureAwait(false);
        await using var command = new SqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(CancellationToken.None).ConfigureAwait(false);
    }
}
