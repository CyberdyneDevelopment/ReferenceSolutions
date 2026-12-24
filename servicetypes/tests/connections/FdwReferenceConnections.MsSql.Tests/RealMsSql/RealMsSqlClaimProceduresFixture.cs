using System.Globalization;
using System.Text.RegularExpressions;
using Fdw.Commands.Data;
using Fdw.Data;
using Fdw.Data.Abstractions;
using Fdw.Data.MsSql;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.MsSql.Tests.RealMsSql;

/// <summary>
/// Gives the stored-procedure tests (FDW-7403) a database of their own, filled with the OpsDb claim table and procedures exactly as the databases repository states them, and a real
/// <see cref="MsSqlConnection"/> to it, so a procedure is run the way the claim service runs it: as an <see cref="ExecuteProcedureCommand{T}"/> through the connection.
/// </summary>
/// <remarks>
/// The server comes from <c>FDW_TEST_MSSQL_CONNECTION</c> (a SQL login that may create a database) and the DDL from the checkout <c>FDW_TEST_DATABASES_PATH</c> names. With the server not
/// set a test reports a visible skip; with it set and the path missing, or a file of it, the fixture fails and so does every test: a test that cannot run for want of its input never passes.
/// </remarks>
public sealed class RealMsSqlClaimProceduresFixture : IAsyncLifetime
{
    /// <summary>The environment variable that holds the connection string of the server.</summary>
    public const string ConnectionVariable = "FDW_TEST_MSSQL_CONNECTION";

    /// <summary>The environment variable that names the databases repository checkout.</summary>
    public const string DatabasesPathVariable = "FDW_TEST_DATABASES_PATH";

    /// <summary>The files of the databases repository the claim procedures need, in the order they are run.</summary>
    public static readonly IReadOnlyList<string> Files =
    [
        "OpsDb/etl/Tables/etl.PipelineRunClaim.sql",
        "OpsDb/etl/Tables/etl.PipelineKeyHold.sql",
        "OpsDb/etl/StoredProcedures/etl.PipelineRunClaimIsBlocked.sql",
        "OpsDb/etl/StoredProcedures/etl.ClaimPipelineRun.sql",
        "OpsDb/etl/StoredProcedures/etl.RenewPipelineRunClaims.sql",
        "OpsDb/etl/StoredProcedures/etl.ReleasePipelineRunClaims.sql",
    ];

    private readonly string? _server = Environment.GetEnvironmentVariable(ConnectionVariable);
    private MsSqlConnection? _connection;

    /// <summary>Gets the name of the throwaway database this run owns.</summary>
    public string Database { get; } = $"fdwsets_{Guid.NewGuid():N}"[..24];

    /// <summary>Skips the calling test visibly when no SQL Server was configured.</summary>
    public void RequireDatabase()
    {
        if (string.IsNullOrWhiteSpace(_server))
            Assert.Skip($"Set {ConnectionVariable} to a SQL Server connection string that may create a database to run the stored-procedure result-set tests.");
    }

    /// <summary>Runs a statement in the throwaway database.</summary>
    /// <param name="sql">The statement.</param>
    /// <returns>A task that completes when it has run.</returns>
    public async Task Exec(string sql)
    {
        RequireDatabase();
        await using var connection = Open();
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Runs a stored procedure of the etl schema through the connection, as the claim service does, and answers every row of every result set.</summary>
    /// <param name="procedure">The procedure's name.</param>
    /// <param name="parameters">The scalar parameters, null stated.</param>
    /// <returns>The rows, each as its columns by name.</returns>
    public async Task<List<Dictionary<string, object?>>> Call(string procedure, params (string Name, object? Value)[] parameters)
    {
        RequireDatabase();
        var schema = new Mock<IContainerSchema>();
        schema.Setup(s => s.Fields).Returns([]);
        var containerType = new Mock<IContainerType>();
        containerType.Setup(t => t.Name).Returns("StoredProcedure");
        var container = new Mock<IDataContainer>();
        container.Setup(c => c.Name).Returns(procedure);
        container.Setup(c => c.Path).Returns(new DatabasePath(string.Empty, "etl", procedure));
        container.Setup(c => c.Schema).Returns(schema.Object);
        container.Setup(c => c.ContainerType).Returns(containerType.Object);
        container.Setup(c => c.SupportedOperations).Returns(["Execute"]);
        var command = new ExecuteProcedureCommand<Dictionary<string, object?>> { Parameters = parameters.ToDictionary(p => p.Name, p => p.Value, StringComparer.Ordinal) };

        var result = await _connection!.Execute<IEnumerable<Dictionary<string, object?>>>(command, container.Object, TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue($"{procedure} through the connection failed: {result.CurrentMessage}");
        return [.. result.Value!];
    }

    /// <inheritdoc />
    public async ValueTask InitializeAsync()
    {
        if (string.IsNullOrWhiteSpace(_server))
            return;

        var root = Environment.GetEnvironmentVariable(DatabasesPathVariable);
        if (string.IsNullOrWhiteSpace(root))
            throw new InvalidOperationException($"{ConnectionVariable} is set, so the stored-procedure result-set tests run, and they need {DatabasesPathVariable} to name a checkout of the databases repository.");

        var missing = Files.Where(file => !File.Exists(Path.Combine(root, file))).ToList();
        if (missing.Count > 0)
            throw new InvalidOperationException($"{DatabasesPathVariable} is '{root}', and it does not hold: {string.Join(", ", missing)}.");

        await using (var master = new SqlConnection(_server))
        {
            await master.OpenAsync(TestContext.Current.CancellationToken);
            await using var create = new SqlCommand($"CREATE DATABASE [{Database}] COLLATE Latin1_General_100_CI_AS_SC_UTF8", master);
            await create.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        }

        await using var connection = Open();
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using (var schema = new SqlCommand("CREATE SCHEMA etl", connection))
            await schema.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);

        foreach (var file in Files)
        {
            var text = await File.ReadAllTextAsync(Path.Combine(root, file), TestContext.Current.CancellationToken);
            foreach (var batch in Regex.Split(text, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase).Where(b => !string.IsNullOrWhiteSpace(b)))
            {
                await using var run = new SqlCommand(batch, connection);
                await run.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
            }
        }

        _connection = Connect(new SqlConnectionStringBuilder(_server));
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (string.IsNullOrWhiteSpace(_server))
            return;

        await using var master = new SqlConnection(_server);
        await master.OpenAsync(TestContext.Current.CancellationToken);
        await using var drop = new SqlCommand(
            $"IF DB_ID(N'{Database}') IS NOT NULL BEGIN ALTER DATABASE [{Database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{Database}]; END",
            master);
        await drop.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    private SqlConnection Open() => new(new SqlConnectionStringBuilder(_server) { InitialCatalog = Database, Pooling = false }.ConnectionString);

    private MsSqlConnection Connect(SqlConnectionStringBuilder server)
    {
        var created = new MsSqlConnectionFactory(NullLogger<MsSqlConnectionFactory>.Instance, NullLogger<MsSqlConnection>.Instance)
        {
            DefaultMaxParametersBeforeTempTable = 50,
            DefaultProbeTimeoutSeconds = 5,
            DefaultSessionContextApplyTimeoutSeconds = 5,
            DefaultBulkCopyBatchSize = 1000,
            DefaultBulkCopyTimeoutSeconds = 300,
            DefaultBulkCopyTableLock = false,
        }.Create(
            new MsSqlConnectionConfiguration
            {
                Name = "Fdw7403Sets",
                Server = server.DataSource.Split(',')[0],
                Port = server.DataSource.Contains(',', StringComparison.Ordinal)
                    ? int.Parse(server.DataSource.Split(',')[1], CultureInfo.InvariantCulture)
                    : 1433,
                Database = Database,
                AuthenticationType = "SqlAuth",
                AdditionalProperties = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Username"] = server.UserID,
                    ["SecretKeyName"] = "Fdw7403Sets",
                    ["SecretManagerName"] = "Fdw7403Sets",
                },
                Encrypt = server.Encrypt != SqlConnectionEncryptOption.Optional,
                TrustServerCertificate = server.TrustServerCertificate,
                EnableConnectionPooling = false,
                MaxPoolSize = 100,
                DefaultSchema = "etl",
                MaxSerialInsert = 1000,
                CommandTimeoutSeconds = 60,
                ConnectionTimeoutSeconds = 30,
            },
            resolvedSecret: server.Password);
        created.IsSuccess.ShouldBeTrue(created.CurrentMessage);
        return created.Value.ShouldBeOfType<MsSqlConnection>();
    }
}
