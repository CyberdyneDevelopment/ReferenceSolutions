using System.Text.Json;
using Azure.Core.Pipeline;
using Fdw.Abstractions;
using Fdw.Results;
using Fdw.Services.Abstractions;
using Fdw.ServiceTypes;
using Fdw.Services.SecretManagers;
using Fdw.Services.SecretManagers.Abstractions;
using Fdw.Services.SecretManagers.Abstractions.Results;
using Fdw.Services.SecretManagers.Commands;
using Fdw.Validation.Configuration;
using FdwReferenceSecretManagers.AzureKeyVault.Configuration;
using FdwReferenceSecretManagers.AzureKeyVault.Registration;
using FdwReferenceSecretManagers.AzureKeyVault.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Reqnroll;

namespace FdwReferenceSecretManagers.AzureKeyVault.Tests.Steps;

/// <summary>
/// The steps of AzureKeyVaultClientSecret.feature (FDW-8561). The real secret manager domain provider reads the stored rows and calls the real Azure
/// provider and factory. "Store" is a secret manager of another kind. Azure itself is <see cref="AzureStub"/>. A save runs what every save runs:
/// <see cref="ConfigurationValidatorRunner"/>, which finds the validator registered for the configuration.
/// </summary>
[Binding]
internal sealed partial class AzureKeyVaultClientSecretSteps : IDisposable
{
    private const string Tenant = "12345678-1234-1234-1234-123456789012";
    private const string StoreName = "Store";
    private const string ClientKey = "azure-client";

    private readonly List<string> _log = [];
    private readonly AzureStub _azure = new(Tenant);
    private readonly HttpClient _http;
    private readonly Dictionary<string, AzureKeyVaultConfiguration> _rows = new(StringComparer.Ordinal);
    private readonly Mock<ISecretManager> _store = new();
    private readonly SecretManagerProvider _managers = new(NullLogger<SecretManagerProvider>.Instance);
    private AzureKeyVaultSecretManagerProvider _azureProvider;
    private AzureKeyVaultConfiguration? _row;
    private IGenericResult? _saved;
    private IGenericResult<ISecretManager>? _resolved;
    private IGenericResult<SecretValue>? _read;
    private OperationCanceledException? _cancel;
    private int _clientSecretReads;

    public AzureKeyVaultClientSecretSteps()
    {
        _http = new HttpClient(_azure);
        _rows[StoreName] = new AzureKeyVaultConfiguration { Id = Guid.CreateVersion7(), Name = StoreName, Domain = "SecretManager", Implementation = StoreName };
        StoreAnswers((_, _) => Task.FromResult(GenericResult<SecretValue>.Success(new SecretValue(ClientKey, "stored-client-value"))));

        var rows = new Mock<IDomainConfigurationProvider<ISecretManagerImplementationConfiguration>>();
        rows.Setup(r => r.Get(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string name, CancellationToken _) => _rows.TryGetValue(name, out var row)
                ? GenericResult<ISecretManagerImplementationConfiguration>.Success(row)
                : TryHashiCorpRow(name, out var hashiCorp)
                    ? GenericResult<ISecretManagerImplementationConfiguration>.Success(hashiCorp!)
                    : GenericResult<ISecretManagerImplementationConfiguration>.Failure(SecretManagerResultCodes.ByName("InvalidExecutionContext")));

        var store = new Mock<IImplementationServiceProvider<ISecretManager, ISecretManagerImplementationConfiguration>>();
        store.Setup(s => s.Create(It.IsAny<ISecretManagerImplementationConfiguration>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<ISecretManager>.Success(_store.Object));

        _azureProvider = AzureProvider(new AzureKeyVaultSecretManagerFactory(
            new CapturingLogger<AzureKeyVaultSecretManagerFactory>(_log),
            new CapturingLogger<AzureKeyVaultSecretManager>(_log)) { Transport = new HttpClientTransport(_http) });

        _managers.Register(rows.Object).IsSuccess.ShouldBeTrue();
        _managers.Register("AzureKeyVault", () => _azureProvider).IsSuccess.ShouldBeTrue();
        _managers.Register(StoreName, () => store.Object).IsSuccess.ShouldBeTrue();
        _managers.Register("HashiCorpVault", HashiCorpProvider).IsSuccess.ShouldBeTrue();
    }

    public void Dispose() => _http.Dispose();

    [Given("an Azure vault row {string} that signs in with {string}")]
    public void AzureRow(string name, string method)
    {
        var row = new AzureKeyVaultConfiguration
        {
            Id = Guid.CreateVersion7(),
            Name = name,
            Domain = "SecretManager",
            Implementation = "AzureKeyVault",
            IsEnabled = true,
            VaultUri = "https://stub.vault.azure.net/",
            AuthenticationMethod = method,
            TenantId = Tenant,
            ClientId = "87654321-4321-4321-4321-210987654321",
            CertificatePath = "/certificates/vault.pfx",
            ClientSecretManagerName = StoreName,
            ClientSecretKeyName = ClientKey,
        };
        _rows[name] = row;
        _row ??= row;
    }

    [Given("the row holds the secret {string} in {string}")]
    public void RowHoldsSecret(string value, string field) => Property(field).SetValue(Row(), value);

    [Given("the host's credential type has thrown nothing")]
    public static void HostTypeHasThrownNothing() => ThrowsWithItsSecretCredentialType.Thrown = null;

    [Given("the row states {string} as {string}")]
    public void RowStates(string field, string value) => Property(field).SetValue(Row(), value);

    [Given("the row states no {string}")]
    public void RowStatesNo(string field) => Property(field).SetValue(Row(), null);

    [Given("the client secret of {string} is in the secret manager {string}")]
    public void ClientSecretIsIn(string name, string managerName) => _rows[name].ClientSecretManagerName = managerName;

    [Given("the secret manager {string} holds {string} under the key {string}")]
    public void StoreHolds(string name, string value, string key)
    {
        name.ShouldBe(StoreName);
        key.ShouldBe(ClientKey);
        StoreAnswers((_, _) => Task.FromResult(GenericResult<SecretValue>.Success(new SecretValue(key, value))));
    }

    [Given("the secret manager {string} reads its own login secret from {string}")]
    public void StoreReadsFrom(string name, string managerName)
    {
        name.ShouldBe(StoreName);
        StoreAnswers(async (_, cancellationToken) => (await _managers.Get(managerName, cancellationToken)).ToNewResult<SecretValue>());
    }

    [Given("there is no secret manager {string}")]
    public void NoManager(string name) => _rows.Remove(name).ShouldBeTrue();

    [Given("reading the client secret fails with {string}")]
    public void ReadFails(string code)
        => StoreAnswers((_, _) => Task.FromResult(GenericResult<SecretValue>.Failure(SecretManagerResultCodes.ByName(code))));

    [Given("reading the client secret is cancelled")]
    public void ReadIsCancelled() => StoreAnswers((_, _) => throw new OperationCanceledException());

    // Why a bare mock: it answers false for AcceptsClientSecret, as a factory written before that member does.
    [Given("the host's Azure factory takes no client secret")]
    public void FactoryTakesNoSecret() => _azureProvider = AzureProvider(new Mock<IAzureKeyVaultSecretManagerFactory>().Object);

    [Given("the Azure vault holds {string} under the key {string}")]
    public void VaultHolds(string value, string key) => _azure.Secrets[key] = value;

    [When("the row is saved")]
    public void Save() => _saved = ConfigurationValidatorRunner.Validate(Row(), new CapturingLogger<AzureKeyVaultConfiguration>(_log));

    [When("the Azure vault {string} is resolved")]
    public async Task Resolve(string name)
    {
        try
        {
            _resolved = await _managers.Get(name, CancellationToken.None);
        }
        catch (OperationCanceledException cancel)
        {
            _cancel = cancel;
        }
    }

    [When("the secret {string} is read from it")]
    public async Task ReadSecret(string key)
        => _read = await Built().Execute(GetSecretManagerCommand.Latest(container: null, secretKey: key), CancellationToken.None);

    [Then("the save is accepted")]
    public void SaveAccepted() => _saved.ShouldNotBeNull().IsSuccess.ShouldBeTrue(Text(_saved));

    [Then("the save is refused over {string}")]
    public void SaveRefused(string field)
    {
        _saved.ShouldNotBeNull().IsSuccess.ShouldBeFalse();
        Text(_saved).ShouldContain(field + " must not be stated");
    }

    [Then("it is refused with {string}")]
    public void RefusedWith(string code)
    {
        _cancel.ShouldBeNull();
        var resolved = _resolved.ShouldNotBeNull();
        resolved.IsSuccess.ShouldBeFalse();
        resolved.Messages.Select(message => message.Code).ShouldContain(code);
    }

    [Then("the refusal states {string}")]
    public void RefusalStates(string text) => Text(_resolved).ShouldContain(text);

    [Then("the refusal does not state {string}")]
    public void RefusalDoesNotState(string text) => Text(_resolved).ShouldNotContain(text);

    [Then("the failure keeps the code {string}")]
    public void KeepsCode(string code) => _resolved.ShouldNotBeNull().Code.ShouldBeSameAs(SecretManagerResultCodes.ByName(code));

    [Then("the failure keeps the code that looking up {string} gives")]
    public async Task KeepsLookupCode(string name)
    {
        var lookup = await _managers.Get(name, CancellationToken.None);
        lookup.IsSuccess.ShouldBeFalse();
        _resolved.ShouldNotBeNull().Code.ShouldBeSameAs(lookup.Code.ShouldNotBeNull());
    }

    // Why this is checked: without the secret in the thrown text, a result and a log without it would prove nothing.
    [Then("the host's credential type threw a text that holds {string}")]
    public static void HostTypeThrew(string value) => ThrowsWithItsSecretCredentialType.Thrown.ShouldNotBeNull().ShouldContain(value);

    [Then("the log holds the event {string}")]
    public void LogHolds(string eventId) => _log.ShouldContain(line => line.StartsWith(eventId + " ", StringComparison.Ordinal));

    [Then("the resolve is cancelled")]
    public void ResolveCancelled()
    {
        _cancel.ShouldNotBeNull();
        _resolved.ShouldBeNull();
    }

    [Then("the secret manager is built")]
    public void IsBuilt() => Built().ShouldBeOfType<AzureKeyVaultSecretManager>();

    [Then("no client secret was read")]
    public void NoClientSecretRead() => _clientSecretReads.ShouldBe(0);

    [Then("the read answers {string}")]
    public void ReadAnswers(string value)
    {
        var read = _read.ShouldNotBeNull();
        read.IsSuccess.ShouldBeTrue(Text(read));
        read.Value.ShouldNotBeNull().GetStringValue().ShouldBe(value);
    }

    [Then("the sign-in sent the client secret {string}")]
    public void SignInSent(string value)
    {
        _azure.ClientSecrets.ShouldNotBeEmpty();
        _azure.ClientSecrets.ShouldAllBe(sent => string.Equals(sent, value, StringComparison.Ordinal));
    }

    [Then("the row still holds no secret")]
    public void RowHoldsNone() => Row().StoredSecretField().ShouldBeNull();

    // Why the log must hold a line: an empty log would pass this without showing anything. Why the messages are also serialized: a value can sit in
    // a property of a message that its text leaves out (FluentValidation's AttemptedValue is one).
    [Then("neither the answer nor the log shows {string}")]
    public void NothingShows(string value)
    {
        _log.ShouldNotBeEmpty();
        _log.ShouldAllBe(line => !line.Contains(value, StringComparison.Ordinal));
        foreach (var answer in new[] { _saved, _resolved, _read, _ran })
        {
            if (answer is null)
                continue;

            Text(answer).ShouldNotContain(value);
            foreach (var message in answer.Messages)
                JsonSerializer.Serialize(message, message.GetType()).ShouldNotContain(value);
        }

        // What a cancel or a constructor threw is an answer too (FDW-8599).
        foreach (var thrown in new Exception?[] { _cancel, _constructorError })
            thrown?.ToString().ShouldNotContain(value);
    }

    private AzureKeyVaultSecretManagerProvider AzureProvider(IAzureKeyVaultSecretManagerFactory factory)
        => new(
            factory,
            new Lazy<IDomainServiceProvider<ISecretManager, ISecretManagerImplementationConfiguration>>(() => _managers),
            new CapturingLogger<AzureKeyVaultSecretManagerProvider>(_log));

    private static System.Reflection.PropertyInfo Property(string name)
        => typeof(AzureKeyVaultConfiguration).GetProperty(name) ?? throw new InvalidOperationException($"The row has no {name}.");

    private static string Text(IGenericResult? result)
        => string.Join(" | ", result.ShouldNotBeNull().Messages.Select(message => $"{message.Code} {message.Message}"));

    private AzureKeyVaultConfiguration Row() => _row ?? throw new InvalidOperationException("The scenario states no row.");

    private ISecretManager Built()
    {
        _cancel.ShouldBeNull();
        var resolved = _resolved.ShouldNotBeNull();
        resolved.IsSuccess.ShouldBeTrue(Text(resolved));
        return resolved.Value.ShouldNotBeNull();
    }

    private void StoreAnswers(Func<ISecretManagerCommand<SecretValue>, CancellationToken, Task<IGenericResult<SecretValue>>> answer)
        => _store.Setup(s => s.Execute(It.IsAny<ISecretManagerCommand<SecretValue>>(), It.IsAny<CancellationToken>()))
            .Returns((ISecretManagerCommand<SecretValue> command, CancellationToken cancellationToken) =>
            {
                _clientSecretReads++;
                return answer(command, cancellationToken);
            });
}
