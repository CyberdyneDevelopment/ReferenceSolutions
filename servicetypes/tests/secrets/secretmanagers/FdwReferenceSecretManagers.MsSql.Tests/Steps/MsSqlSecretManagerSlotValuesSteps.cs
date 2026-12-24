using System;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Abstractions;
using Fdw.Results;
using Fdw.Services.Abstractions;
using Fdw.Services.Data.Configuration;
using Fdw.Services.SecretManagers;
using Fdw.Services.SecretManagers.Abstractions;
using FdwReferenceSecretManagers.MsSql.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Reqnroll;

namespace FdwReferenceSecretManagers.MsSql.Tests.Steps;

/// <summary>
/// The steps of MsSqlSecretManagerSlotValues.feature (FDW-8433): the secret manager provider reads the stored row and builds the manager; the
/// implementation provider records the configuration it was handed.
/// </summary>
/// <remarks>The scenarios set a placeholder variable, which is process-wide, so the feature does not run beside others.</remarks>
[Binding]
internal sealed class MsSqlSecretManagerSlotValuesSteps : IDisposable
{
    private const string Variable = "databases__devConfigurationDb";

    // The variable a scenario may set, with its value before the scenario: what Dispose puts back.
    private readonly (string Name, string? Value) _before = (Variable, Environment.GetEnvironmentVariable(Variable));
    private MsSqlSecretManagerConfiguration? _stored;
    private MsSqlSecretManagerConfiguration? _built;
    private IGenericResult<ISecretManager>? _result;

    public MsSqlSecretManagerSlotValuesSteps() => Environment.SetEnvironmentVariable(Variable, null);

    public void Dispose() => Environment.SetEnvironmentVariable(_before.Name, _before.Value);

    [Given("the environment states {string} as {string}")]
    public void EnvironmentStates(string name, string value)
    {
        name.ShouldBe(_before.Name);
        Environment.SetEnvironmentVariable(name, value);
    }

    [Given("a stored SQL Server secret manager {string} with the database {string}")]
    public void Stored(string name, string database)
        => _stored = new MsSqlSecretManagerConfiguration
        {
            Id = Guid.CreateVersion7(),
            Name = name,
            Domain = "SecretManager",
            Implementation = "MsSql",
            Server = "sql.example",
            Database = database,
            Port = 1433,
            Schema = "sec",
            TableName = "Secret",
        };

    [When("the secret manager {string} is resolved")]
    public async Task Resolve(string name)
    {
        var rows = new Mock<IDomainConfigurationProvider<ISecretManagerImplementationConfiguration>>();
        rows.Setup(r => r.Get(name, It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<ISecretManagerImplementationConfiguration>.Success(Row()));
        var implementation = new Mock<IImplementationServiceProvider<ISecretManager, ISecretManagerImplementationConfiguration>>();
        implementation.Setup(i => i.Create(It.IsAny<ISecretManagerImplementationConfiguration>(), It.IsAny<CancellationToken>()))
            .Callback<ISecretManagerImplementationConfiguration, CancellationToken>(
                (configuration, _) => _built = configuration.ShouldBeOfType<MsSqlSecretManagerConfiguration>())
            .ReturnsAsync(GenericResult<ISecretManager>.Success(new Mock<ISecretManager>().Object));

        var managers = new SecretManagerProvider(NullLogger<SecretManagerProvider>.Instance, new SlotValues());
        managers.Register(rows.Object).IsSuccess.ShouldBeTrue();
        managers.Register("MsSql", () => implementation.Object).IsSuccess.ShouldBeTrue();

        _result = await managers.Get(name, CancellationToken.None);
    }

    [Then("the row passes its own rules")]
    public void PassesItsRules()
    {
        var validated = Row().Validate();
        validated.IsSuccess.ShouldBeTrue(validated.CurrentMessage);
        validated.Value.ShouldNotBeNull().IsValid.ShouldBeTrue();
    }

    [Then("the secret manager is built with the database {string}")]
    public void BuiltDatabase(string database)
    {
        var result = _result.ShouldNotBeNull();
        result.IsSuccess.ShouldBeTrue(result.CurrentMessage);
        _built.ShouldNotBeNull().Database.ShouldBe(database);
    }

    [Then("the row still states the database {string}")]
    public void StoredStill(string database) => Row().Database.ShouldBe(database);

    private MsSqlSecretManagerConfiguration Row() => _stored ?? throw new InvalidOperationException("The scenario states no row.");
}
