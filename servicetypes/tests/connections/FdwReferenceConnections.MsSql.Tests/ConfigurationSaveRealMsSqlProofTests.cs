using System.Globalization;
using Fdw.Commands.Data;
using Fdw.Commands.Data.Abstractions;
using Fdw.Commands.Data.Abstractions.Timeouts;
using Fdw.Data;
using Fdw.Data.Abstractions;
using Fdw.Data.MsSql;
using Fdw.Results;
using Fdw.Services.Connections.Abstractions;
using FdwReferenceConnections.MsSql.TestDouble;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.MsSql.Tests;

/// <summary>
/// FDW-6345, the data path owner's two conditions before the data option tables' DDL (DataOption-setup, on FDW-6332): a rule is
/// versioned on write by <see cref="ConfigurationSaveCommand{T}"/> through a real <see cref="MsSqlConnection"/>, on a table that is not
/// one of the configuration tables, and two writers, one after the other or at the same moment, leave exactly one current row with every
/// successful version in history (Mike, 2026-11-16: no version column, last writer wins). They run the real path: the connection's
/// assembled expansion, which runs read, close and insert in one transaction.
/// </summary>
/// <remarks>
/// These prove behavior FDW already has, so no code change makes them red: a red result is the finding, filed to the data path owner
/// before the DDL. Skipped unless FDW_GOLDEN_SQLSERVER names a SQL Server whose login may create and drop a database (the throwaway server
/// build-agent starts for the golden tests); each test makes its own scratch database and drops it.
/// </remarks>
public sealed class ConfigurationSaveRealMsSqlProofTests
{
    private const string Variable = "FDW_GOLDEN_SQLSERVER";
    private const string Table = "ProofRule";
    private const string AuditTable = "ProofAudit";

    private static readonly Guid RuleId = Guid.Parse("0193a4f1-7c2e-7b10-9a33-5f0e2b9c4d18");
    private static readonly Guid AuditId = Guid.Parse("0193a4f1-7c2e-7b10-9a33-5f0e2b9c4d19");

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ASaveVersionsARowOfATableOutsideTheConfigurationTables()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var scratch = await Scratch.Create(cancellationToken);

        var seeded = await Save(scratch.Connection, scratch.Container, "East", replacesCurrent: false, cancellationToken);
        seeded.IsSuccess.ShouldBeTrue(seeded.CurrentMessage);
        var changed = await Save(scratch.Connection, scratch.Container, "West", replacesCurrent: true, cancellationToken);

        changed.IsSuccess.ShouldBeTrue(changed.CurrentMessage);
        changed.Value.ShouldNotBeNull().Retired.Count.ShouldBe(1);
        var rows = await scratch.Rows(cancellationToken);
        rows.Count.ShouldBe(2);
        rows.ShouldContain(r => !r.IsCurrent && r.Name == "East");
        rows.ShouldContain(r => r.IsCurrent && r.Name == "West");
    }

    // Mike (2026-11-16): no version column, so a change made from an older read is last writer wins, and every version stays in history.
    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task OfTwoWritersFromOneReadTheLastWinsAndBothStayInHistory()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var scratch = await Scratch.Create(cancellationToken);
        var seeded = await Save(scratch.Connection, scratch.Container, "East", replacesCurrent: false, cancellationToken);
        seeded.IsSuccess.ShouldBeTrue(seeded.CurrentMessage);

        var first = await Save(scratch.Connection, scratch.Container, "West", replacesCurrent: true, cancellationToken);
        var last = await Save(scratch.Connection, scratch.Container, "North", replacesCurrent: true, cancellationToken);

        first.IsSuccess.ShouldBeTrue(first.CurrentMessage);
        last.IsSuccess.ShouldBeTrue(last.CurrentMessage);
        var rows = await scratch.Rows(cancellationToken);
        rows.Select(r => r.Name).ShouldBe(["East", "West", "North"], ignoreOrder: true);
        rows.Where(r => r.IsCurrent).ShouldHaveSingleItem().Name.ShouldBe("North");
    }

    // Two saves at the same moment on two connections. Each runs read, close and insert in one transaction, so whichever way they interleave
    // the table ends with exactly one current row, every save that succeeded is in history, and a save that lost answers a failure rather
    // than throwing or leaving the rule with no current row.
    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task TwoConcurrentWritersLeaveExactlyOneCurrentRow()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var scratch = await Scratch.Create(cancellationToken);
        var seeded = await Save(scratch.Connection, scratch.Container, "East", replacesCurrent: false, cancellationToken);
        seeded.IsSuccess.ShouldBeTrue(seeded.CurrentMessage);
        var second = scratch.NewConnection();

        var saves = await Task.WhenAll(
            Save(scratch.Connection, scratch.Container, "West", replacesCurrent: true, cancellationToken),
            Save(second, scratch.Container, "North", replacesCurrent: true, cancellationToken));

        saves.Count(s => s.IsSuccess).ShouldBeGreaterThanOrEqualTo(1);
        var rows = await scratch.Rows(cancellationToken);
        rows.Count(r => r.IsCurrent).ShouldBe(1);
        rows.Count.ShouldBe(1 + saves.Count(s => s.IsSuccess));
    }

    // The service writes a rule, then its audit entry, then commits (write -> record -> commit), all in one unit of work, and rolls back before
    // commit when any write fails. These prove that on real SQL Server for the connection's own unit of work, the thing the rule service depends on:
    // a save run through the unit's transaction runs its read, close and insert as steps of that transaction, not in one of its own that would
    // commit apart from it. The failing write is a value too long for its column, an error SQL Server raises inside the transaction.
    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task AFailedSecondWriteOfAnAddLeavesNothingInTheRuleOrAuditTable()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var scratch = await Scratch.Create(cancellationToken);
        var begun = await scratch.Connection.BeginTransaction(cancellationToken);
        begun.IsSuccess.ShouldBeTrue(begun.CurrentMessage);
        var unit = begun.Value.ShouldNotBeNull();
        await using (unit.ConfigureAwait(false))
        {
            var rule = await SaveIn(unit, scratch.Container, RuleId, "East", replacesCurrent: false, cancellationToken);
            var audit = await SaveIn(unit, scratch.AuditContainer, AuditId, "added East", replacesCurrent: false, cancellationToken);
            var failed = await SaveIn(unit, scratch.AuditContainer, Guid.NewGuid(), new string('x', 300), replacesCurrent: false, cancellationToken);

            rule.IsSuccess.ShouldBeTrue(rule.CurrentMessage);
            audit.IsSuccess.ShouldBeTrue(audit.CurrentMessage);
            failed.IsSuccess.ShouldBeFalse();
            var rolledBack = await unit.Rollback(cancellationToken);
            rolledBack.IsSuccess.ShouldBeTrue(rolledBack.CurrentMessage);
        }

        (await scratch.Rows(Table, RuleId, cancellationToken)).ShouldBeEmpty();
        (await scratch.Rows(AuditTable, AuditId, cancellationToken)).ShouldBeEmpty();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task AFailedSecondWriteOfAChangeLeavesTheOldVersionCurrentAndNoAuditEntry()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var scratch = await Scratch.Create(cancellationToken);
        var seeded = await Save(scratch.Connection, scratch.Container, "East", replacesCurrent: false, cancellationToken);
        seeded.IsSuccess.ShouldBeTrue(seeded.CurrentMessage);
        var begun = await scratch.Connection.BeginTransaction(cancellationToken);
        begun.IsSuccess.ShouldBeTrue(begun.CurrentMessage);
        var unit = begun.Value.ShouldNotBeNull();
        await using (unit.ConfigureAwait(false))
        {
            var rule = await SaveIn(unit, scratch.Container, RuleId, "West", replacesCurrent: true, cancellationToken);
            var audit = await SaveIn(unit, scratch.AuditContainer, AuditId, "changed to West", replacesCurrent: false, cancellationToken);
            var failed = await SaveIn(unit, scratch.AuditContainer, Guid.NewGuid(), new string('x', 300), replacesCurrent: false, cancellationToken);

            rule.IsSuccess.ShouldBeTrue(rule.CurrentMessage);
            audit.IsSuccess.ShouldBeTrue(audit.CurrentMessage);
            failed.IsSuccess.ShouldBeFalse();
            var rolledBack = await unit.Rollback(cancellationToken);
            rolledBack.IsSuccess.ShouldBeTrue(rolledBack.CurrentMessage);
        }

        var rows = await scratch.Rows(Table, RuleId, cancellationToken);
        rows.ShouldHaveSingleItem().ShouldBe(new StoredRow("East", true));
        (await scratch.Rows(AuditTable, AuditId, cancellationToken)).ShouldBeEmpty();
    }

    // The same two writes, committed: both rows are there. Without this the two tests above could pass by writing nothing at all.
    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task TheSameWritesCommittedLeaveTheNewVersionAndTheAuditEntry()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var scratch = await Scratch.Create(cancellationToken);
        var seeded = await Save(scratch.Connection, scratch.Container, "East", replacesCurrent: false, cancellationToken);
        seeded.IsSuccess.ShouldBeTrue(seeded.CurrentMessage);
        var begun = await scratch.Connection.BeginTransaction(cancellationToken);
        begun.IsSuccess.ShouldBeTrue(begun.CurrentMessage);
        var unit = begun.Value.ShouldNotBeNull();
        await using (unit.ConfigureAwait(false))
        {
            var rule = await SaveIn(unit, scratch.Container, RuleId, "West", replacesCurrent: true, cancellationToken);
            var audit = await SaveIn(unit, scratch.AuditContainer, AuditId, "changed to West", replacesCurrent: false, cancellationToken);
            rule.IsSuccess.ShouldBeTrue(rule.CurrentMessage);
            audit.IsSuccess.ShouldBeTrue(audit.CurrentMessage);
            var committed = await unit.Commit(cancellationToken);
            committed.IsSuccess.ShouldBeTrue(committed.CurrentMessage);
        }

        var rows = await scratch.Rows(Table, RuleId, cancellationToken);
        rows.Count.ShouldBe(2);
        rows.ShouldContain(r => !r.IsCurrent && r.Name == "East");
        rows.ShouldContain(r => r.IsCurrent && r.Name == "West");
        (await scratch.Rows(AuditTable, AuditId, cancellationToken)).ShouldHaveSingleItem().Name.ShouldBe("changed to West");
    }

    private static Task<IGenericResult<ConfigurationWriteResult>> SaveIn(
        IDataConnectionTransaction unit, IDataContainer container, Guid id, string name, bool replacesCurrent, CancellationToken cancellationToken)
        => unit.Execute<ConfigurationWriteResult>(
            new ConfigurationSaveCommand<ProofRuleRecord>(new ProofRuleRecord { Id = id, Name = name }, replacesCurrent),
            container,
            cancellationToken);

    // FDW-10217: the connection allows 60 seconds. A writer in another transaction holds the row, so the delete waits until its own limit ends it.
    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ACommandWithItsOwnTimeoutStopsAtItInsideATransactionAndTheFailureSaysWhoSetIt()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var scratch = await Scratch.Create(cancellationToken);
        var seeded = await Save(scratch.Connection, scratch.Container, "East", replacesCurrent: false, cancellationToken);
        seeded.IsSuccess.ShouldBeTrue(seeded.CurrentMessage);
        var metadata = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        CommandTimeoutPolicy.Set(metadata, TimeSpan.FromSeconds(1), "step 'Nightly'");

        var holding = (await scratch.NewConnection().BeginTransaction(cancellationToken)).Value.ShouldNotBeNull();
        await using (holding.ConfigureAwait(false))
        {
            var held = await holding.Execute<int>(new DeleteCommand { AllRows = true }, scratch.Container, cancellationToken);
            held.IsSuccess.ShouldBeTrue(held.CurrentMessage);
            var waiting = (await scratch.Connection.BeginTransaction(cancellationToken)).Value.ShouldNotBeNull();
            await using (waiting.ConfigureAwait(false))
            {
                var stopped = await waiting.Execute<int>(new DeleteCommand { AllRows = true, Metadata = metadata }, scratch.Container, cancellationToken);

                stopped.IsFailure.ShouldBeTrue();
                stopped.Messages.Select(message => message.Code).ShouldContain("MSSQL-81010");
                stopped.Messages.Select(message => message.Message).ShouldContain(text => text.Contains("step 'Nightly'", StringComparison.Ordinal));
            }
        }
    }

    private static Task<IGenericResult<ConfigurationWriteResult>> Save(
        MsSqlConnection connection, IDataContainer container, string name, bool replacesCurrent, CancellationToken cancellationToken)
        => connection.Execute<ConfigurationWriteResult>(
            new ConfigurationSaveCommand<ProofRuleRecord>(new ProofRuleRecord { Id = RuleId, Name = name }, replacesCurrent),
            container,
            cancellationToken);

    private sealed record StoredRow(string Name, bool IsCurrent);

    // A scratch database holding one table shaped as the data option rule table is planned: RowId, Id (no default), a text column, and the
    // versioning columns with their defaults; one current row per Id (Mike, 2026-11-16: no version column).
    private sealed class Scratch : IAsyncDisposable
    {
        private readonly string _server;
        private readonly string _database;

        private Scratch(string server, string database, MsSqlConnection connection, IDataContainer container, IDataContainer auditContainer)
        {
            _server = server;
            _database = database;
            Connection = connection;
            Container = container;
            AuditContainer = auditContainer;
        }

        public MsSqlConnection Connection { get; }

        public IDataContainer Container { get; }

        /// <summary>Gets the container of the second table, shaped as the first, that the audit entry of a write goes to.</summary>
        public IDataContainer AuditContainer { get; }

        /// <summary>A second connection to the scratch database, for a writer running beside the first.</summary>
        public MsSqlConnection NewConnection() => Connect(new SqlConnectionStringBuilder(_server), _database);

        public static async Task<Scratch> Create(CancellationToken cancellationToken)
        {
            var variable = Environment.GetEnvironmentVariable(Variable);
            Assert.SkipUnless(!string.IsNullOrWhiteSpace(variable), $"{Variable} names no SQL Server: the FDW-6345 proofs need a throwaway server.");
            var server = new SqlConnectionStringBuilder(variable);
            var database = $"fdw6345_{Guid.NewGuid():N}"[..20];
            await Execute(server.ConnectionString, [$"CREATE DATABASE [{database}]"], cancellationToken);
            await Execute(
                new SqlConnectionStringBuilder(server.ConnectionString) { InitialCatalog = database }.ConnectionString,
                [
                    .. TableStatements(Table),
                    .. TableStatements(AuditTable),
                ],
                cancellationToken);
            return new Scratch(server.ConnectionString, database, Connect(server, database), RuleContainer(Table), RuleContainer(AuditTable));
        }

        public Task<List<StoredRow>> Rows(CancellationToken cancellationToken) => Rows(Table, RuleId, cancellationToken);

        public async Task<List<StoredRow>> Rows(string table, Guid id, CancellationToken cancellationToken)
        {
            var rows = new List<StoredRow>();
            var connection = new SqlConnection(new SqlConnectionStringBuilder(_server) { InitialCatalog = _database }.ConnectionString);
            await using (connection.ConfigureAwait(false))
            {
                await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
                var command = new SqlCommand($"SELECT [Name], IsCurrent FROM dbo.{table} WHERE Id = @Id", connection);
                await using (command.ConfigureAwait(false))
                {
                    command.Parameters.AddWithValue("@Id", id);
                    var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
                    await using (reader.ConfigureAwait(false))
                    {
                        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                            rows.Add(new StoredRow(reader.GetString(0), reader.GetBoolean(1)));
                    }
                }
            }

            return rows;
        }

        public async ValueTask DisposeAsync()
        {
            await Execute(_server, [$"ALTER DATABASE [{_database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE", $"DROP DATABASE [{_database}]"], CancellationToken.None);
        }

        private static string[] TableStatements(string table) =>
        [
            $"CREATE TABLE dbo.{table} (RowId INT IDENTITY(1,1) NOT NULL PRIMARY KEY, Id UNIQUEIDENTIFIER NOT NULL, "
            + "[Name] VARCHAR(200) NOT NULL, IsCurrent BIT NOT NULL DEFAULT 1, IsDeleted BIT NOT NULL DEFAULT 0, "
            + "ModifyDate DATETIMEOFFSET NOT NULL DEFAULT (sysdatetimeoffset()))",
            $"CREATE INDEX IX_{table}_Id ON dbo.{table}(Id)",
            $"CREATE UNIQUE INDEX UX_{table}_Id_Current ON dbo.{table}(Id) WHERE IsCurrent = 1",
        ];

        private static MsSqlConnection Connect(SqlConnectionStringBuilder server, string database)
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
                    Name = "Fdw6345Proof",
                    Server = server.DataSource.Split(',')[0],
                    Port = server.DataSource.Contains(',', StringComparison.Ordinal)
                        ? int.Parse(server.DataSource.Split(',')[1], CultureInfo.InvariantCulture)
                        : 1433,
                    Database = database,
                    AuthenticationType = "SqlAuth",
                    AdditionalProperties = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["Username"] = server.UserID,
                        ["SecretKeyName"] = "Fdw6345Proof",
                        ["SecretManagerName"] = "Fdw6345Proof",
                    },
                    Encrypt = server.Encrypt != SqlConnectionEncryptOption.Optional,
                    TrustServerCertificate = server.TrustServerCertificate,
                    EnableConnectionPooling = false,
                    MaxPoolSize = 100,
                    DefaultSchema = "dbo",
                    MaxSerialInsert = 1000,
                    CommandTimeoutSeconds = 60,
                    ConnectionTimeoutSeconds = 30,
                },
                resolvedSecret: server.Password);
            created.IsSuccess.ShouldBeTrue(created.CurrentMessage);
            return created.Value.ShouldBeOfType<MsSqlConnection>();
        }

        // The container as the planned DDL declares it: Id is the Logical key and is not system provided; RowId and the versioning columns are.
        private static IDataContainer RuleContainer(string table)
        {
            IField[] fields =
            [
                Field("RowId", typeof(int), "Int32", systemProvided: true, identity: true),
                Field("Id", typeof(Guid), "Guid"),
                Field("Name", typeof(string), "String"),
                Field("IsCurrent", typeof(bool), "Boolean", systemProvided: true),
                Field("IsDeleted", typeof(bool), "Boolean", systemProvided: true),
                Field("ModifyDate", typeof(DateTimeOffset), "DateTimeOffset", systemProvided: true),
            ];
            var schema = new Mock<IContainerSchema>();
            schema.Setup(s => s.Fields).Returns(fields);
            // Why stated: the MsSql query translator the replacing save's read goes through calls these two members of the schema, and a Moq mock answers null for a member it
            // was not told about (a failed first run: "Value cannot be null (Parameter 'source')" while translating the query). A read that projects names its fields, so every
            // field is returned here.
            schema.Setup(s => s.GetReturnedFields(It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<bool>())).Returns(fields);
            schema.Setup(s => s.Get(It.IsAny<string>())).Returns((string name) => fields.FirstOrDefault(f => string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase)));
            // The real SQL Server table option, and its operations stated on the container as a built container states them (FDW-6684): a command whose
            // operation the container does not state is refused before anything is sent.
            var tableType = ContainerTypes.ByName("Table").ShouldBeOfType<TableContainerType>();
            var container = new Mock<IDataContainer>();
            container.Setup(c => c.SupportedOperations).Returns(tableType.SupportedOperations.ToArray());
            container.Setup(c => c.Name).Returns(table);
            container.As<IStorageContainer>().Setup(c => c.Name).Returns(table);
            container.Setup(c => c.Path).Returns(new DatabasePath(string.Empty, "dbo", table));
            container.Setup(c => c.Schema).Returns(schema.Object);
            container.Setup(c => c.ContainerType).Returns(tableType);
            container.Setup(c => c.Keys).Returns(new List<IContainerKey> { LogicalKey(table, "Id") });
            container.Setup(c => c.ReferencingKeys).Returns(GenericResult<IReadOnlyList<ReferencingKeyBinding>>.Success([]));
            return container.Object;
        }

        private static IField Field(string name, Type clrType, string typeName, bool systemProvided = false, bool identity = false)
        {
            var fieldType = new Mock<IFieldType>();
            fieldType.Setup(t => t.ClrType).Returns(clrType);
            fieldType.Setup(t => t.TypeName).Returns(typeName);
            var field = new Mock<IField>();
            field.Setup(f => f.Name).Returns(name);
            field.Setup(f => f.FieldType).Returns(fieldType.Object);
            field.Setup(f => f.IsNullable).Returns(false);
            field.Setup(f => f.IsSystemProvided).Returns(systemProvided);
            field.Setup(f => f.IsIdentity).Returns(identity);
            field.Setup(f => f.IsComputed).Returns(false);
            return field.Object;
        }

        private static IContainerKey LogicalKey(string table, string field)
        {
            var local = new Mock<IDataField>();
            local.Setup(f => f.Name).Returns(field);
            var keyField = new Mock<IContainerKeyField>();
            keyField.Setup(k => k.LocalField).Returns(local.Object);
            var key = new Mock<IContainerKey>();
            key.Setup(k => k.KeyName).Returns($"PK_{table}_Logical");
            key.Setup(k => k.KeyType).Returns((KeyTypeBase)KeyTypes.ByName("Logical"));
            key.Setup(k => k.KeyFields).Returns(new List<IContainerKeyField> { keyField.Object });
            return key.Object;
        }

        private static async Task Execute(string connectionString, IEnumerable<string> statements, CancellationToken cancellationToken)
        {
            var connection = new SqlConnection(connectionString);
            await using (connection.ConfigureAwait(false))
            {
                await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
                foreach (var statement in statements)
                {
                    var command = new SqlCommand(statement, connection);
                    await using (command.ConfigureAwait(false))
                    {
                        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
                    }
                }
            }
        }
    }
}
