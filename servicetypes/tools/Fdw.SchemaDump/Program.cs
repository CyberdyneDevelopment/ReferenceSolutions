using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Data.DataStores.SqlServer.Catalog;
using Fdw.Data.MsSql;
using Fdw.Data.SchemaImporters.Abstractions.Configuration;
using Fdw.Services.Connections.MsSql;
using Fdw.Services.Connections.Sql;
using FdwReferenceConnections.MsSql;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;

namespace Fdw.SchemaDump;

/// <summary>
/// Connects to a database and writes out the schema it finds.
/// </summary>
/// <remarks>
/// The output is a DataStoreConfiguration — the same shape configurationSchema.json declares and
/// the same shape the importer hands the rest of the stack. That is the point of the tool: it does
/// not invent a reporting format, so what it prints can be pasted into a schema file or diffed
/// against one.
/// </remarks>
public static class Program
{
    // Why a static instance: JsonSerializerOptions caches its own reflection metadata, so building
    // one per call re-does that work — which is what CA1869 is pointing at. One dump, one writer.
    private static readonly JsonSerializerOptions SchemaJson = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>Entry point.</summary>
    /// <param name="args">Connection string, then optionally an output path.</param>
    public static async Task<int> Main(string[] args)
    {
        if (args.Length == 0 || args[0] is "-h" or "--help")
        {
            Console.Error.WriteLine("""
                fdw-schema — read a live database's schema and print it as a DataStoreConfiguration.

                  fdw-schema "<connection-string>" [--out <file>] [--quiet]

                  --out <file>   write to a file instead of stdout
                  --quiet        suppress the importer's own log lines on stderr

                The connection string is passed through untouched, so anything SqlConnection accepts
                works. Nothing is written to the database; the importer only reads catalogue views.
                """);
            return args.Length == 0 ? 2 : 0;
        }

        string connectionString = args[0];
        string? outPath = null;
        bool quiet = false;
        for (int i = 1; i < args.Length; i++)
        {
            if (args[i] == "--out" && i + 1 < args.Length) { outPath = args[++i]; continue; }
            if (args[i] == "--quiet") { quiet = true; continue; }
            Console.Error.WriteLine($"unrecognised argument: {args[i]}");
            return 2;
        }

        // Why a real logger rather than NullLogger: the importer reports what it skipped and why,
        // and a schema dump that silently omitted a table would be worse than one that failed.
        using var loggerFactory = LoggerFactory.Create(b => b
            .AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace)
            .SetMinimumLevel(quiet ? LogLevel.Warning : LogLevel.Information));

        // Why the catalog importer over a connection and not SqlServerSchemaImporter (FDW-5876, FDW-5951): the importer reads the catalog
        // through a connection, so a SQL Server connection built from the connection string is all it takes, and nothing here opens the
        // database itself.
        var connection = CreateConnection(connectionString, loggerFactory);
        var importer = new SqlServerCatalogImporter(
            new SqlServerCatalogReader(connection, loggerFactory.CreateLogger<SqlServerCatalogReader>()),
            loggerFactory.CreateLogger<SqlServerCatalogImporter>());

        // Validate first so an unreachable server is reported as that, rather than as an empty schema.
        var reachable = await importer.Validate(CancellationToken.None).ConfigureAwait(false);
        if (!reachable.IsSuccess)
        {
            Console.Error.WriteLine($"cannot reach the database: {reachable.CurrentMessage}");
            return 1;
        }

        var imported = await importer.Import(new SchemaImporterOptions { IncludeExtendedProperties = false }, CancellationToken.None).ConfigureAwait(false);
        if (!imported.IsSuccess)
        {
            Console.Error.WriteLine($"schema import failed: {imported.CurrentMessage}");
            return 1;
        }

        string json = JsonSerializer.Serialize(imported.Value, SchemaJson);

        if (outPath is null)
        {
            Console.Out.WriteLine(json);
        }
        else
        {
            await File.WriteAllTextAsync(outPath, json, CancellationToken.None).ConfigureAwait(false);
            Console.Error.WriteLine($"wrote {outPath}");
        }

        return 0;
    }

    // Settings the connection type requires and a read of the catalog never uses: a command is as long as the longest query the importer makes,
    // the probe, session context and bulk copy are not reached, and no catalog query carries parameters that would need a temp table.
    private const int CommandTimeoutSeconds = 120;
    private const int ProbeTimeoutSeconds = 5;
    private const int SessionContextApplyTimeoutSeconds = 5;
    private const int MaxParametersBeforeTempTable = 50;
    private const int BulkCopyBatchSize = 1000;
    private const int BulkCopyTimeoutSeconds = 300;
    private const int MaxSerialInsert = 1000;

    // A SQL Server connection over the connection string exactly as given (anything SqlConnection accepts works). The configuration only
    // describes it: the server and database named by the string, and how it authenticates.
    private static MsSqlConnection CreateConnection(string connectionString, ILoggerFactory loggerFactory)
    {
        var builder = new SqlConnectionStringBuilder(connectionString);
        return new MsSqlConnection(
            loggerFactory.CreateLogger<MsSqlConnection>(),
            new MsSqlConnectionConfiguration
            {
                Name = "fdw-schema",
                Server = builder.DataSource,
                // Why 0: the port, if the string names one, is part of Server as the string gave it.
                Port = 0,
                Database = builder.InitialCatalog,
                AuthenticationType = builder.IntegratedSecurity ? "WindowsAuth" : "SqlAuth",
                Encrypt = builder.Encrypt != SqlConnectionEncryptOption.Optional,
                EnableConnectionPooling = builder.Pooling,
                MaxPoolSize = builder.MaxPoolSize,
                DefaultSchema = "dbo",
                MaxSerialInsert = MaxSerialInsert,
                CommandTimeoutSeconds = CommandTimeoutSeconds,
                ConnectionTimeoutSeconds = builder.ConnectTimeout,
            },
            connectionString,
            CommandTimeoutSeconds)
        {
            TranslationSettings = TranslationSettings.Resolve(null, MaxParametersBeforeTempTable),
            ProbeTimeoutSeconds = ProbeTimeoutSeconds,
            SessionContextApplyTimeoutSeconds = SessionContextApplyTimeoutSeconds,
            BulkCopySettings = new MsSqlBulkCopySettings(BulkCopyBatchSize, BulkCopyTimeoutSeconds, false),
        };
    }
}
