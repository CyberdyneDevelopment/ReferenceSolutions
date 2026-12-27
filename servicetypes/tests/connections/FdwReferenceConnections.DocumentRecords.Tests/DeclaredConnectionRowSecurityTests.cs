using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Documents.Records.Abstractions;
using Fdw.Documents.Records.Abstractions.Commands;
using Fdw.Documents.Records.Abstractions.Results;
using Fdw.Results;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Connections.MsSql;
using Fdw.Services.Data;
using Fdw.Services.Data.Configuration;
using Fdw.Services.SecretManagers;
using Fdw.Services.SecretManagers.Abstractions;
using Fdw.Web.Http.Abstractions.Security;
using FdwReferenceConnections.DocumentRecords.Tests.Scenarios;
using FdwReferenceConnections.MsSql;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.DocumentRecords.Tests;

/// <summary>
/// Two people use one connection that the host declares, on a real SQL Server with row security on the document records tables (FDW-10428). Each has an organization
/// of their own, and each command asks for one organization, so only the row policy keeps one person from the other's rows.
/// </summary>
/// <remarks>Skipped unless <c>FDW_TEST_MSSQL_CONNECTION</c> and <c>FDW_TEST_DOCUMENTRECORDS_DDL</c> are set. The class makes its own database and drops it.</remarks>
public sealed class DeclaredConnectionRowSecurityTests : IAsyncLifetime
{
    private const string ConnectionName = "OperationsRecords";
    private const string ManagerName = "TestSecrets";
    private const string SecretName = "TestServer";

    // A person sees the rows of the organizations they are a member of, in the tenant they work in.
    private static readonly string[] RowSecurity =
    [
        "CREATE TABLE dbo.Member (OrganizationId UNIQUEIDENTIFIER NOT NULL, TenantId UNIQUEIDENTIFIER NOT NULL, UserId UNIQUEIDENTIFIER NOT NULL)",
        """
        CREATE FUNCTION dbo.fn_Member(@OrganizationId UNIQUEIDENTIFIER) RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed FROM dbo.Member AS m
             WHERE m.OrganizationId = @OrganizationId
               AND m.UserId = CAST(SESSION_CONTEXT(N'UserId') AS UNIQUEIDENTIFIER)
               AND m.TenantId = CAST(SESSION_CONTEXT(N'TenantId') AS UNIQUEIDENTIFIER)
        """,
        """
        CREATE SECURITY POLICY dbo.MemberPolicy
            ADD FILTER PREDICATE dbo.fn_Member(OrganizationId) ON doc.OrganizationRevision,
            ADD FILTER PREDICATE dbo.fn_Member(OrganizationId) ON doc.RecordNode
            WITH (STATE = ON)
        """,
    ];

    private readonly string _database = $"docrls_{Guid.NewGuid():N}"[..20];
    private readonly AuthenticationContextAccessor _accessor = new();
    private readonly Person _ann = new();
    private readonly Person _ben = new();

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        if (!ScratchDocumentRecordsDb.Configured)
            return;

        await ScratchDocumentRecordsDb.Run(
            ScratchDocumentRecordsDb.ServerConnection!, $"CREATE DATABASE [{_database}] COLLATE {await ScratchDocumentRecordsDb.DeployCollation()}");
        var ddl = Path.Combine(ScratchDocumentRecordsDb.DdlFolder!, "doc");
        foreach (var file in new[] { "doc.sql", Path.Combine("Tables", "doc.OrganizationRevision.sql"), Path.Combine("Tables", "doc.RecordNode.sql") })
        {
            foreach (var batch in ScratchDocumentRecordsDb.Batches(await File.ReadAllTextAsync(Path.Combine(ddl, file))))
                await ScratchDocumentRecordsDb.Run(Database(), batch);
        }

        foreach (var statement in RowSecurity)
            await ScratchDocumentRecordsDb.Run(Database(), statement);

        foreach (var person in new[] { _ann, _ben })
        {
            await ScratchDocumentRecordsDb.Run(
                Database(), $"INSERT INTO dbo.Member (OrganizationId, TenantId, UserId) VALUES ('{person.OrganizationId:D}', '{person.TenantId:D}', '{person.Id:D}')");
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (ScratchDocumentRecordsDb.Configured)
        {
            await ScratchDocumentRecordsDb.Run(
                ScratchDocumentRecordsDb.ServerConnection!, $"ALTER DATABASE [{_database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_database}];");
        }
    }

    // The write raises the revision and saves the node in one transaction; the read runs outside one.
    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task EachPersonWritesAndReadsTheirOwnRowsAndNotTheOthers()
    {
        ScratchDocumentRecordsDb.Require();
        var connection = await Declared();
        var annsNode = Node(_ann);
        var bensNode = Node(_ben);

        (await Start(connection, _ann)).IsSuccess.ShouldBeTrue();
        (await Start(connection, _ben)).IsSuccess.ShouldBeTrue();
        (await Save(connection, _ann, annsNode, 1)).Value.ShouldBe(2);
        (await Save(connection, _ben, bensNode, 1)).Value.ShouldBe(2);

        (await Read(connection, _ann, annsNode)).Value.ShouldNotBeNull().Id.ShouldBe(annsNode.Id);
        (await Read(connection, _ben, bensNode)).Value.ShouldNotBeNull().Id.ShouldBe(bensNode.Id);
        NotFound(await Read(connection, _ann, bensNode));
        NotFound(await Read(connection, _ben, annsNode));
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task AWriteToTheOthersOrganizationIsRefusedInItsTransactionAndWritesNothing()
    {
        ScratchDocumentRecordsDb.Require();
        var connection = await Declared();
        var intruding = Node(_ben);
        (await Start(connection, _ben)).IsSuccess.ShouldBeTrue();

        NotFound(await Save(connection, _ann, intruding, 1));

        NotFound(await Read(connection, _ben, intruding));
        (await As(_ben, () => connection.Execute(new GetOrganizationRevisionCommand(_ben.OrganizationId), TestContext.Current.CancellationToken)))
            .Value.ShouldNotBeNull().Revision.ShouldBe(1);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task WithNobodySignedInNoRowIsFound()
    {
        ScratchDocumentRecordsDb.Require();
        var connection = await Declared();
        var node = Node(_ann);
        (await Start(connection, _ann)).IsSuccess.ShouldBeTrue();
        (await Save(connection, _ann, node, 1)).IsSuccess.ShouldBeTrue();

        var read = await As(null, () => connection.Execute(new GetRecordNodeCommand(node.OrganizationId, node.Id), TestContext.Current.CancellationToken));

        NotFound(read);
    }

    private static void NotFound(IGenericResult result)
    {
        result.IsFailure.ShouldBeTrue();
        result.Code.ShouldBeSameAs(DocumentRecordResultCodes.ByName("DocumentRecordNotFound"));
    }

    private static RecordNode Node(Person person) => new(Guid.CreateVersion7(), person.OrganizationId);

    private Task<IGenericResult<IOrganizationRevision>> Start(MsSqlDocumentRecordConnection connection, Person person)
        => As(person, () => connection.Execute(new StartOrganizationRevisionCommand(person.OrganizationId, person.TenantId), TestContext.Current.CancellationToken));

    private Task<IGenericResult<long>> Save(MsSqlDocumentRecordConnection connection, Person person, RecordNode node, long expectedRevision)
        => As(person, () => connection.Execute(new SaveRecordNodeCommand(node.OrganizationId, node, expectedRevision), TestContext.Current.CancellationToken));

    private Task<IGenericResult<IRecordNode>> Read(MsSqlDocumentRecordConnection connection, Person person, RecordNode node)
        => As(person, () => connection.Execute(new GetRecordNodeCommand(node.OrganizationId, node.Id), TestContext.Current.CancellationToken));

    // Runs a command with one person signed in. The accessor holds the person for this call only.
    private async Task<T> As<T>(Person? person, Func<Task<T>> command)
    {
        _accessor.Current = person;
        try
        {
            return await command();
        }
        finally
        {
            _accessor.Current = null;
        }
    }

    // The connection as a host opens one its configurationSchema.json declares: by its own kind, with the password from a declared secret manager.
    private async Task<MsSqlDocumentRecordConnection> Declared()
    {
        var schema = new ConfigurationSchema();
        schema.Connections.Add(Configuration());
        var services = new ServiceCollection().AddSingleton<IMsSqlConnectionFactory>(
            new MsSqlConnectionFactory(NullLogger<MsSqlConnectionFactory>.Instance, NullLogger<MsSqlConnection>.Instance, _accessor)
            {
                DefaultMaxParametersBeforeTempTable = 50,
                DefaultProbeTimeoutSeconds = 5,
                DefaultSessionContextApplyTimeoutSeconds = 5,
                DefaultBulkCopyBatchSize = 1000,
                DefaultBulkCopyTimeoutSeconds = 300,
                DefaultBulkCopyTableLock = false,
            }).BuildServiceProvider();
        var secrets = new SchemaSecretManagerProvider(new Dictionary<string, ISecretManager>(StringComparer.Ordinal) { [ManagerName] = Secrets() });

        var opened = await new DeclaredConnectionProvider(schema, services, secrets, NullLoggerFactory.Instance)
            .Get(ConnectionName, TestContext.Current.CancellationToken);

        opened.IsSuccess.ShouldBeTrue(opened.CurrentMessage);
        return new MsSqlDocumentRecordConnection(opened.Value.ShouldBeOfType<MsSqlConnection>());
    }

    private static ISecretManager Secrets()
    {
        var manager = new Mock<ISecretManager>();
        manager.Setup(m => m.Name).Returns(ManagerName);
        manager.Setup(m => m.Execute(It.IsAny<ISecretManagerCommand<SecretValue>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<SecretValue>.Success(new SecretValue(SecretName, Server().Password)));
        return manager.Object;
    }

    private MsSqlConnectionConfiguration Configuration()
    {
        var server = Server();
        var address = server.DataSource.Split(',');
        return new MsSqlConnectionConfiguration
        {
            Name = ConnectionName,
            Implementation = "MsSql",
            Server = address[0],
            Port = address.Length > 1 ? int.Parse(address[1], CultureInfo.InvariantCulture) : 1433,
            Database = _database,
            AuthenticationType = "SqlAuth",
            AdditionalProperties = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["Username"] = server.UserID,
                ["SecretKeyName"] = SecretName,
                ["SecretManagerName"] = ManagerName,
            },
            Encrypt = server.Encrypt != SqlConnectionEncryptOption.Optional,
            TrustServerCertificate = server.TrustServerCertificate,

            // One pooled connection, so both people's commands run on the same physical connection.
            EnableConnectionPooling = true,
            MinPoolSize = 0,
            MaxPoolSize = 1,
            DefaultSchema = "doc",
            MaxSerialInsert = 1000,
            CommandTimeoutSeconds = 60,
            ConnectionTimeoutSeconds = 30,
        };
    }

    private static SqlConnectionStringBuilder Server() => new(ScratchDocumentRecordsDb.ServerConnection);

    private string Database() => new SqlConnectionStringBuilder(ScratchDocumentRecordsDb.ServerConnection) { InitialCatalog = _database, Pooling = false }.ConnectionString;

    private sealed record RecordNode(Guid Id, Guid OrganizationId) : IRecordNode
    {
        public string Kind => "Folder";

        public Guid? ParentId => null;

        public string Name => "Contracts";
    }

    // A signed-in person with a tenant and an organization of their own.
    private sealed class Person : IAuthenticationContext
    {
        public Guid Id { get; } = Guid.CreateVersion7();

        public Guid TenantId { get; } = Guid.CreateVersion7();

        public Guid OrganizationId { get; } = Guid.CreateVersion7();

        public string UserId => Id.ToString("D", CultureInfo.InvariantCulture);

        public string Username => UserId;

        public IDictionary<string, object> Claims { get; } = new Dictionary<string, object>(StringComparer.Ordinal);

        public IEnumerable<string> Roles => [];

        public IEnumerable<string> Permissions => [];

        public bool IsAuthenticated => true;

        public SecurityMethodBase AuthenticationMethod => (SecurityMethodBase)SecurityMethods.ByName("None");

        public DateTimeOffset? ExpiresAt => null;

        public Guid? ActiveTenantId => TenantId;

        public Guid? ActiveOrgId => OrganizationId;

        public bool IsSystemContext => false;
    }
}
