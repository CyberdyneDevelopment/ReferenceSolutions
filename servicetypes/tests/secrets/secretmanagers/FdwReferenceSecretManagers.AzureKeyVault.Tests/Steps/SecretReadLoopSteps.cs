using Fdw.Results;
using Fdw.Services.Abstractions;
using Fdw.Services.SecretManagers;
using Fdw.Services.SecretManagers.Abstractions;
using Fdw.Services.SecretManagers.Commands;
using Fdw.ServiceTypes;
using FdwReferenceSecretManagers.HashiCorpVault;
using FdwReferenceSecretManagers.HashiCorpVault.Configuration;
using FdwReferenceSecretManagers.HashiCorpVault.Registration;
using Microsoft.Extensions.Logging.Abstractions;
using Reqnroll;

namespace FdwReferenceSecretManagers.AzureKeyVault.Tests.Steps;

/// <summary>
/// The steps of SecretReadLoops.feature (FDW-8574). HashiCorp Vault secret managers are built by their real provider and factory, through the same
/// domain provider as the Azure ones, so a loop can pass through both kinds. HashiCorp Vault itself is <see cref="StubHashiCorpVault"/>.
/// </summary>
internal sealed partial class AzureKeyVaultClientSecretSteps
{
    // Why a limit: before FDW-8574 such a read never ended, and a step that waits for it must fail rather than stop the run.
    private static readonly TimeSpan ReadLimit = TimeSpan.FromSeconds(30);

    private readonly Dictionary<string, HashiCorpVaultConfiguration> _hashiCorpRows = new(StringComparer.Ordinal);
    private readonly StubHashiCorpVault _hashiCorp = new();
    private IGenericResult<SecretValue>[] _sideBySide = [];

    [Given("a HashiCorp Vault row {string} whose login secret is in {string}")]
    public void HashiCorpRow(string name, string loginManager)
        => _hashiCorpRows[name] = new HashiCorpVaultConfiguration
        {
            Id = Guid.CreateVersion7(),
            Name = name,
            Domain = "SecretManager",
            Implementation = "HashiCorpVault",
            Address = "https://hashicorp.example",
            Engine = "KeyValue",
            Mount = "secret",
            AuthMethod = "Token",
            AuthSecretManagerName = loginManager,
            AuthSecretKeyName = ClientKey,
        };

    [Given("the HashiCorp Vault holds {string}")]
    public void HashiCorpHolds(string value) => _hashiCorp.Value = value;

    [Given("the secret manager {string} answers only when two reads have asked")]
    public void StoreWaitsForTwo(string name)
    {
        name.ShouldBe(StoreName);
        var asked = 0;
        var both = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        StoreAnswers(async (_, cancellationToken) =>
        {
            if (Interlocked.Increment(ref asked) == 2)
                both.TrySetResult();

            await both.Task.WaitAsync(ReadLimit, cancellationToken);
            return GenericResult<SecretValue>.Success(new SecretValue(ClientKey, "stub-token"));
        });
    }

    [When("reading the client secret works again")]
    public void ReadingWorksAgain()
        => StoreAnswers((_, _) => Task.FromResult(GenericResult<SecretValue>.Success(new SecretValue(ClientKey, "stub-token"))));

    [When("the secret {string} is read from the secret manager {string}")]
    public async Task ReadFrom(string key, string name)
    {
        _cancel = null;
        try
        {
            _read = await ReadOnce(key, name).WaitAsync(ReadLimit);
        }
        catch (OperationCanceledException cancel)
        {
            _cancel = cancel;
        }
    }

    [When("the secret {string} is read from the secret manager {string} twice side by side")]
    public async Task ReadTwiceSideBySide(string key, string name)
        => _sideBySide = await Task.WhenAll(ReadOnce(key, name), ReadOnce(key, name)).WaitAsync(ReadLimit);

    [Then("the read is refused with {string}")]
    public void ReadRefused(string code)
    {
        _cancel.ShouldBeNull();
        var read = _read.ShouldNotBeNull();
        read.IsSuccess.ShouldBeFalse();
        read.Messages.Select(message => message.Code).ShouldContain(code);
    }

    [Then("the read is cancelled")]
    public void ReadCancelled() => _cancel.ShouldNotBeNull();

    [Then("both reads answer {string}")]
    public void BothAnswer(string value)
    {
        _sideBySide.Length.ShouldBe(2);
        foreach (var read in _sideBySide)
        {
            read.IsSuccess.ShouldBeTrue(Text(read));
            read.Value.ShouldNotBeNull().GetStringValue().ShouldBe(value);
        }
    }

    private HashiCorpVaultSecretManagerProvider HashiCorpProvider()
        => new(new HashiCorpVaultSecretManagerFactory(
            NullLoggerFactory.Instance,
            _hashiCorp,
            new Lazy<IDomainServiceProvider<ISecretManager, ISecretManagerImplementationConfiguration>>(() => _managers))
        {
            DefaultRequestTimeoutSeconds = 30,
        });

    private bool TryHashiCorpRow(string name, out ISecretManagerImplementationConfiguration? row)
    {
        row = _hashiCorpRows.TryGetValue(name, out var found) ? found : null;
        return row is not null;
    }

    private async Task<IGenericResult<SecretValue>> ReadOnce(string key, string name)
    {
        var manager = await _managers.Get(name, CancellationToken.None);
        if (!manager.IsSuccess || manager.Value is null)
            return manager.ToNewResult<SecretValue>();

        return await manager.Value.Execute(GetSecretManagerCommand.Latest(container: null, secretKey: key), CancellationToken.None);
    }
}
