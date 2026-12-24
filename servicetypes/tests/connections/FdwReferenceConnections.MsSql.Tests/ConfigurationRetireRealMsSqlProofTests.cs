using System.Globalization;
using Fdw.Commands.Data;
using Fdw.Commands.Data.Abstractions;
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
/// FDW-9173: a retire of configuration rows through a real <see cref="MsSqlConnection"/> answers the durable Id (the Logical key) of each row it closes, beside the field its
/// children reference. A data store's tree is retired this way (a data path under its store, a data container under its path, each referenced by the parent's RowId), and what
/// observes the removal of a child (FDW-8006, the data store provider since FDW-8740) refuses the whole write when the answer carries no Id: hs876 saw every delete, connect
/// and tree save of a store with a tree answer 400 SERVICES-21070 while the retire itself had succeeded. The unit tests' gateway answers keys; these run the connection's
/// own expansion against real SQL Server tables shaped as data.DataPath and data.DataContainer.
/// </summary>
/// <remarks>Skipped unless FDW_GOLDEN_SQLSERVER names a SQL Server whose login may create and drop a database; each test makes its own scratch database and drops it.</remarks>
public sealed class ConfigurationRetireRealMsSqlProofTests
{
    private const string Variable = "FDW_GOLDEN_SQLSERVER";
    private const string PathTable = "ProofPath";
    private const string ContainerTable = "ProofContainer";
    private const int StoreRowId = 8;

    private static readonly Guid PathId = Guid.Parse("0193a4f1-7c2e-7b10-9a33-5f0e2b9c4d01");
    private static readonly Guid FirstContainerId = Guid.Parse("0193a4f1-7c2e-7b10-9a33-5f0e2b9c4d02");
    private static readonly Guid SecondContainerId = Guid.Parse("0193a4f1-7c2e-7b10-9a33-5f0e2b9c4d03");

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ADeleteOfAStoresPathsAnswersEachRowsRowIdAndItsDurableId()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var scratch = await Scratch.Create(cancellationToken);

        var retired = await scratch.Connection.Execute<ConfigurationWriteResult>(
            new ConfigurationRetireCommand(new Dictionary<string, object?> { ["OwnerRowId"] = StoreRowId }, markDeleted: true), scratch.Paths, cancellationToken);

        retired.IsSuccess.ShouldBeTrue(retired.CurrentMessage);
        var rows = retired.Value.ShouldNotBeNull().Retired;
        var row = rows.ShouldHaveSingleItem();
        row["Id"].ShouldBe(PathId);
        row["RowId"].ShouldBeOfType<int>();
        (await scratch.Count(PathTable, "IsDeleted = 1 AND IsCurrent = 1", cancellationToken)).ShouldBe(1);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ASupersedeOfAStoresPathsAnswersTheDurableIdToo()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var scratch = await Scratch.Create(cancellationToken);

        var retired = await scratch.Connection.Execute<ConfigurationWriteResult>(
            new ConfigurationRetireCommand(new Dictionary<string, object?> { ["OwnerRowId"] = StoreRowId }, markDeleted: false), scratch.Paths, cancellationToken);

        retired.IsSuccess.ShouldBeTrue(retired.CurrentMessage);
        retired.Value.ShouldNotBeNull().Retired.ShouldHaveSingleItem()["Id"].ShouldBe(PathId);
        (await scratch.Count(PathTable, "IsCurrent = 0", cancellationToken)).ShouldBe(1);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ARetireOfAPathsContainersAnswersEachContainersDurableIdAlthoughNothingReferencesThem()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var scratch = await Scratch.Create(cancellationToken);
        var path = await scratch.Connection.Execute<ConfigurationWriteResult>(
            new ConfigurationRetireCommand(new Dictionary<string, object?> { ["OwnerRowId"] = StoreRowId }, markDeleted: true), scratch.Paths, cancellationToken);
        var pathRowId = path.Value.ShouldNotBeNull().Retired.ShouldHaveSingleItem()["RowId"];

        var retired = await scratch.Connection.Execute<ConfigurationWriteResult>(
            new ConfigurationRetireCommand(new Dictionary<string, object?> { ["PathRowId"] = pathRowId }, markDeleted: true), scratch.Containers, cancellationToken);

        retired.IsSuccess.ShouldBeTrue(retired.CurrentMessage);
        retired.Value.ShouldNotBeNull().Retired.Select(row => row["Id"]).ShouldBe([FirstContainerId, SecondContainerId], ignoreOrder: true);
        (await scratch.Count(ContainerTable, "IsDeleted = 1", cancellationToken)).ShouldBe(2);
    }

    // A scratch database holding the two tables of a store's tree as data.DataPath and data.DataContainer shape them: RowId, Id (no default), the parent's RowId, a name and the
    // versioning columns; one path under store row 8 holding two containers.
    private sealed class Scratch : IAsyncDisposable
    {
        private readonly string _server;
        private readonly string _database;

        private Scratch(string server, string database, MsSqlConnection connection, IDataContainer paths, IDataContainer containers)
        {
            _server = server;
            _database = database;
            Connection = connection;
            Paths = paths;
            Containers = containers;
        }

        public MsSqlConnection Connection { get; }

        public IDataContainer Paths { get; }

        public IDataContainer Containers { get; }

        public static async Task<Scratch> Create(CancellationToken cancellationToken)
        {
            var variable = Environment.GetEnvironmentVariable(Variable);
            Assert.SkipUnless(!string.IsNullOrWhiteSpace(variable), $"{Variable} names no SQL Server: the FDW-9173 proofs need a throwaway server.");
            var server = new SqlConnectionStringBuilder(variable);
            var database = $"fdw9173_{Guid.NewGuid():N}"[..20];
            await Execute(server.ConnectionString, [$"CREATE DATABASE [{database}]"], cancellationToken);
            await Execute(
                new SqlConnectionStringBuilder(server.ConnectionString) { InitialCatalog = database }.ConnectionString,
                [
                    TableStatement(PathTable, "OwnerRowId"),
                    ParentKeyIndexStatement(PathTable, "OwnerRowId"),
                    TableStatement(ContainerTable, "PathRowId"),
                    ParentKeyIndexStatement(ContainerTable, "PathRowId"),
                    $"INSERT dbo.{PathTable} (Id, OwnerRowId, [Name]) VALUES ('{PathId}', {StoreRowId.ToString(CultureInfo.InvariantCulture)}, 'dbo')",
                    $"INSERT dbo.{ContainerTable} (Id, PathRowId, [Name]) SELECT '{FirstContainerId}', RowId, 'Orders' FROM dbo.{PathTable}",
                    $"INSERT dbo.{ContainerTable} (Id, PathRowId, [Name]) SELECT '{SecondContainerId}', RowId, 'Lines' FROM dbo.{PathTable}",
                ],
                cancellationToken);
            return new Scratch(server.ConnectionString, database, Connect(server, database), Container(PathTable, "OwnerRowId", referencedBy: ContainerTable), Container(ContainerTable, "PathRowId", referencedBy: null));
        }

        public async Task<int> Count(string table, string where, CancellationToken cancellationToken)
        {
            var connection = new SqlConnection(new SqlConnectionStringBuilder(_server) { InitialCatalog = _database }.ConnectionString);
            await using (connection.ConfigureAwait(false))
            {
                await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
                var command = new SqlCommand($"SELECT COUNT(*) FROM dbo.{table} WHERE {where}", connection);
                await using (command.ConfigureAwait(false))
                {
                    return (int)(await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false)).ShouldNotBeNull();
                }
            }
        }

        public async ValueTask DisposeAsync()
        {
            await Execute(_server, [$"ALTER DATABASE [{_database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE", $"DROP DATABASE [{_database}]"], CancellationToken.None);
        }

        private static string TableStatement(string table, string parentColumn)
            => $"CREATE TABLE dbo.{table} (RowId INT IDENTITY(1,1) NOT NULL PRIMARY KEY, Id UNIQUEIDENTIFIER NOT NULL, {parentColumn} INT NOT NULL, "
                + "[Name] VARCHAR(200) NOT NULL, IsCurrent BIT NOT NULL DEFAULT 1, IsDeleted BIT NOT NULL DEFAULT 0, "
                + "ModifyDate DATETIMEOFFSET NOT NULL DEFAULT (sysdatetimeoffset()))";

        // Why (FDW-9487): a configuration retire closes or deletes the rows its parent key selects with WITH (FORCESEEK), so the table
        // needs an index on that key, as every ConfigurationDb table has (databases scripts/read-key-index-check.py, write keys).
        // Without it SQL Server cannot plan the retire (error 8622).
        private static string ParentKeyIndexStatement(string table, string parentColumn)
            => $"CREATE INDEX IX_{table}_{parentColumn} ON dbo.{table}({parentColumn})";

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
                    Name = "Fdw9173Proof",
                    Server = server.DataSource.Split(',')[0],
                    Port = server.DataSource.Contains(',', StringComparison.Ordinal)
                        ? int.Parse(server.DataSource.Split(',')[1], CultureInfo.InvariantCulture)
                        : 1433,
                    Database = database,
                    AuthenticationType = "SqlAuth",
                    AdditionalProperties = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["Username"] = server.UserID,
                        ["SecretKeyName"] = "Fdw9173Proof",
                        ["SecretManagerName"] = "Fdw9173Proof",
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

        // The container as the DDL declares it: Id is the Logical key and not system provided; RowId and the versioning columns are. The paths' children reference RowId.
        private static IDataContainer Container(string table, string parentColumn, string? referencedBy)
        {
            IField[] fields =
            [
                Field("RowId", typeof(int), "Int32", systemProvided: true, identity: true),
                Field("Id", typeof(Guid), "Guid"),
                Field(parentColumn, typeof(int), "Int32"),
                Field("Name", typeof(string), "String"),
                Field("IsCurrent", typeof(bool), "Boolean", systemProvided: true),
                Field("IsDeleted", typeof(bool), "Boolean", systemProvided: true),
                Field("ModifyDate", typeof(DateTimeOffset), "DateTimeOffset", systemProvided: true),
            ];
            var schema = new Mock<IContainerSchema>();
            schema.Setup(s => s.Fields).Returns(fields);
            schema.Setup(s => s.GetReturnedFields(It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<bool>())).Returns(fields);
            schema.Setup(s => s.Get(It.IsAny<string>())).Returns((string name) => fields.FirstOrDefault(f => string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase)));
            var tableType = ContainerTypes.ByName("Table").ShouldBeOfType<TableContainerType>();
            var container = new Mock<IDataContainer>();
            container.Setup(c => c.SupportedOperations).Returns(tableType.SupportedOperations.ToArray());
            container.Setup(c => c.Name).Returns(table);
            container.As<IStorageContainer>().Setup(c => c.Name).Returns(table);
            container.Setup(c => c.Path).Returns(new DatabasePath(string.Empty, "dbo", table));
            container.Setup(c => c.Schema).Returns(schema.Object);
            container.Setup(c => c.ContainerType).Returns(tableType);
            container.Setup(c => c.Keys).Returns(new List<IContainerKey> { LogicalKey(table, "Id") });
            container.Setup(c => c.ReferencingKeys).Returns(GenericResult<IReadOnlyList<ReferencingKeyBinding>>.Success(referencedBy is null ? [] : ReferencedByRowId(referencedBy)));
            return container.Object;
        }

        // The children of a path point at its RowId (data.DataContainer.DataPathRowId references data.DataPath.RowId), never at its Id.
        private static IReadOnlyList<ReferencingKeyBinding> ReferencedByRowId(string ownerTable)
        {
            var referenced = new Mock<IDataField>();
            referenced.Setup(f => f.Name).Returns("RowId");
            var keyField = new Mock<IContainerKeyField>();
            keyField.Setup(k => k.ReferencedField).Returns(referenced.Object);
            var key = new Mock<IContainerKey>();
            key.Setup(k => k.KeyName).Returns($"FK_{ownerTable}_Parent");
            key.Setup(k => k.KeyFields).Returns(new List<IContainerKeyField> { keyField.Object });
            var owner = new Mock<IDataContainer>();
            owner.Setup(c => c.Name).Returns(ownerTable);
            return [new ReferencingKeyBinding(key.Object, owner.Object)];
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
