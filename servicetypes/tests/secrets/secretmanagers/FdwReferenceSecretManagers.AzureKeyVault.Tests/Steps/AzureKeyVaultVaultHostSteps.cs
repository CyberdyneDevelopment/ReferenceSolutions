using Fdw.Results;
using Fdw.ServiceTypes;
using Fdw.Validation.Configuration;
using FdwReferenceSecretManagers.AzureKeyVault.Configuration;
using FdwReferenceSecretManagers.AzureKeyVault.Registration;
using Reqnroll;

namespace FdwReferenceSecretManagers.AzureKeyVault.Tests.Steps;

/// <summary>The steps of AzureKeyVaultVaultHosts.feature (FDW-8804).</summary>
/// <remarks>A host's change of a default is kept for the whole process, so the feature does not run beside others and puts the default back.</remarks>
[Binding]
internal sealed class AzureKeyVaultVaultHostSteps : IDisposable
{
    private readonly AzureKeyVaultSecretManagerType _type = new();
    private readonly List<string> _log = [];
    private bool _changed;
    private AzureKeyVaultConfiguration? _row;
    private IGenericResult? _saved;

    public void Dispose()
    {
        if (_changed)
            ServiceTypeDefaults.Override(_type, AzureKeyVaultHostSuffixes.Field, _type.DeclaredDefaults[AzureKeyVaultHostSuffixes.Field]);
    }

    [Given("a host that sets the accepted vault host suffixes to {string}")]
    public void HostSetsSuffixes(string suffixes)
        => Change(suffixes.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));

    [Given("a host that sets the accepted vault host suffixes to nothing")]
    public void HostSetsNone() => Change([]);

    [Given("a host that sets the accepted vault host suffixes to a blank one")]
    public void HostSetsBlank() => Change([" "]);

    [Given("an Azure vault row {string} at {string}")]
    public void RowAt(string name, string address)
        => _row = new AzureKeyVaultConfiguration
        {
            Id = Guid.CreateVersion7(),
            Name = name,
            Domain = "SecretManager",
            Implementation = AzureKeyVaultConfiguration.ConfigurationName,
            IsEnabled = true,
            VaultUri = address,
            AuthenticationMethod = "ManagedIdentity",
        };

    [When("the vault row is saved")]
    public void Save()
        => _saved = ConfigurationValidatorRunner.Validate(_row.ShouldNotBeNull(), new CapturingLogger<AzureKeyVaultConfiguration>(_log));

    [Then("the vault row is accepted")]
    public void SaveAccepted() => _saved.ShouldNotBeNull().IsSuccess.ShouldBeTrue(Text());

    [Then("the vault row is refused")]
    public void SaveRefused() => _saved.ShouldNotBeNull().IsSuccess.ShouldBeFalse();

    [Then("the vault row is refused over {string}")]
    public void SaveRefused(string field)
    {
        SaveRefused();
        Text().ShouldContain(field);
    }

    [Then("the vault refusal lists the suffix {string}")]
    public void RefusalLists(string suffix) => Text().ShouldContain(suffix);

    [Then("the vault refusal states {string}")]
    public void RefusalStates(string text) => Text().ShouldContain(text);

    private void Change(string[] suffixes)
    {
        ServiceTypeDefaults.Override(_type, AzureKeyVaultHostSuffixes.Field, suffixes);
        _changed = true;
    }

    private string Text()
        => string.Join(" | ", _saved.ShouldNotBeNull().Messages.Select(message => $"{message.Code} {message.Message}"));
}
