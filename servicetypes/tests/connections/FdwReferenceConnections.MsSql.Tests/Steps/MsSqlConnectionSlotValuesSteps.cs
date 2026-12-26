using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Abstractions;
using Fdw.Configuration;
using Fdw.Results;
using Fdw.Services.Abstractions;
using Fdw.Services.Connections;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Connections.MsSql;
using Fdw.Services.Data.Configuration;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.SecretManagers.Abstractions;
using Microsoft.Extensions.Logging.Abstractions;
using Reqnroll;

namespace FdwReferenceConnections.MsSql.Tests.Steps;

/// <summary>
/// The steps of MsSqlConnectionSlotValues.feature (FDW-8433): the connection provider builds the connection with the SQL Server kind's own provider
/// and factory. Building opens nothing.
/// </summary>
/// <remarks>The scenarios set a placeholder variable, which is process-wide, so the feature does not run beside others.</remarks>
[Binding]
internal sealed class MsSqlConnectionSlotValuesSteps : IDisposable
{
    private const string Variable = "databases__devOpsDb";

    // The variable a scenario may set, with its value before the scenario: what Dispose puts back.
    private readonly (string Name, string? Value) _before = (Variable, Environment.GetEnvironmentVariable(Variable));
    private MsSqlConnectionConfiguration? _stored;
    private IGenericResult<IGenericConnection>? _built;

    public MsSqlConnectionSlotValuesSteps() => Environment.SetEnvironmentVariable(Variable, null);

    public void Dispose() => Environment.SetEnvironmentVariable(_before.Name, _before.Value);

    [Given("the environment states {string} as {string}")]
    public void EnvironmentStates(string name, string value)
    {
        name.ShouldBe(_before.Name);
        Environment.SetEnvironmentVariable(name, value);
    }

    [Given("a stored SQL Server connection {string} with the database {string}")]
    public void Stored(string name, string database)
        => _stored = new MsSqlConnectionConfiguration
        {
            Id = Guid.CreateVersion7(),
            Name = name,
            Domain = "Connection",
            Implementation = "MsSql",
            Server = "127.0.0.1",
            Database = database,
            Port = 1,
            Encrypt = true,
            EnableConnectionPooling = true,
            MaxPoolSize = 100,
            DefaultSchema = "dbo",
            MaxSerialInsert = 1000,
            CommandTimeoutSeconds = 5,
            ConnectionTimeoutSeconds = 1,
            AuthenticationType = "WindowsAuth",
        };

    [When("the connection {string} is resolved")]
    public async Task Resolve(string name)
    {
        var rows = new Mock<IConnectionConfigurationProvider>();
        rows.Setup(r => r.Get(name, It.IsAny<int>(), It.IsAny<ConfigurationReadOptions>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IConnectionImplementationConfiguration>.Success(Row()));
        var disabled = new Mock<IConnectionDisabledStates>();
        disabled.Setup(d => d.Read(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<ConnectionDisabledRecord?>.Success(null));

        var factory = new MsSqlConnectionFactory(NullLogger<MsSqlConnectionFactory>.Instance, NullLogger<MsSqlConnection>.Instance)
        {
            DefaultMaxParametersBeforeTempTable = 50,
            DefaultProbeTimeoutSeconds = 5,
            DefaultSessionContextApplyTimeoutSeconds = 5,
            DefaultBulkCopyBatchSize = 1000,
            DefaultBulkCopyTimeoutSeconds = 300,
            DefaultBulkCopyTableLock = false,
        };
        var purposes = new Mock<IConnectionPurposeGate>();
        purposes.Setup(gate => gate.Admit(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(GenericResult.Success());
        purposes.Setup(gate => gate.AdmitOwnData(It.IsAny<Guid>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>())).ReturnsAsync(GenericResult.Success());
        var connections = new ConnectionProvider(disabled.Object, purposes.Object, NullLogger<ConnectionProvider>.Instance, new SlotValues());
        connections.Register(rows.Object).IsSuccess.ShouldBeTrue();
        connections.Register("MsSql", () => new MsSqlConnectionProvider(factory, new Mock<ISecretManagerProvider>(MockBehavior.Strict).Object, new AuthenticationContextAccessor()))
            .IsSuccess.ShouldBeTrue();

        _built = await connections.Get(name, CancellationToken.None);
    }

    [Then("the connection's database is {string}")]
    public void BuiltDatabase(string database)
    {
        var built = Built();
        built.IsSuccess.ShouldBeTrue(built.CurrentMessage);
        built.Value.ShouldBeOfType<MsSqlConnection>().Database.ShouldBe(database);
    }

    [Then("the stored row still states the database {string}")]
    public void StoredStill(string database) => Row().Database.ShouldBe(database);

    [Then("resolving fails and says {string}")]
    public void FailsAndSays(string text)
    {
        var built = Built();
        built.IsFailure.ShouldBeTrue();
        string.Join(" | ", built.Messages.Select(message => message.Message)).ShouldContain(text, Case.Sensitive);
    }

    private MsSqlConnectionConfiguration Row() => _stored ?? throw new InvalidOperationException("The scenario states no row.");

    private IGenericResult<IGenericConnection> Built() => _built ?? throw new InvalidOperationException("The scenario reads the result before it resolved.");
}
