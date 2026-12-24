using Fdw.Results;
using Fdw.Services.SecretManagers.Abstractions;
using Fdw.Services.SecretManagers.Commands;
using FdwReferenceSecretManagers.AzureKeyVault.CredentialTypes;
using FdwReferenceSecretManagers.AzureKeyVault.Services;
using Reqnroll;

namespace FdwReferenceSecretManagers.AzureKeyVault.Tests.Steps;

/// <summary>
/// The steps of AzureKeyVaultHostCredentialErrors.feature (FDW-8599). They share the rows, the stub and the log of
/// <see cref="AzureKeyVaultClientSecretSteps"/>, so a secret is shown nowhere that step checks.
/// </summary>
internal sealed partial class AzureKeyVaultClientSecretSteps
{
    private IGenericResult? _ran;
    private Exception? _constructorError;

    [Given("the host's credential type throws {string} with the secret when it is asked for a token")]
    public static void HostTypeThrows(string kind)
    {
        TokenThrowsItsSecretCredentialType.Kind = kind;
        TokenThrowsItsSecretCredentialType.Thrown = null;
        TokenThrowsItsSecretCredentialType.Asked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    [Given("the row checks the vault when it is built")]
    public void RowChecksVault() => Row().ValidateOnStartup = true;

    [Given("the sign-in service refuses the client secret with {string}")]
    public void SignInRefuses(string error) => _azure.TokenError = error;

    [When("the command {string} is run on it")]
    public async Task RunCommand(string command) => _ran = await Run(command, CancellationToken.None);

    [When("the command {string} is run on it and the caller cancels while the token is asked for")]
    public async Task RunCommandAndCancel(string command)
    {
        using var caller = new CancellationTokenSource();
        var run = Run(command, caller.Token);

        // Why wait: the cancel must come while the host's type is being asked for a token.
        await TokenThrowsItsSecretCredentialType.Asked.Task.WaitAsync(TimeSpan.FromSeconds(30));
        await caller.CancelAsync();
        try
        {
            _ran = await run;
        }
        catch (OperationCanceledException cancel)
        {
            _cancel = cancel;
        }
    }

    // The constructor that builds the credential from the row itself, with no transport: it fails before any call leaves the process.
    [When("the Azure vault {string} is built with the older constructor")]
    public void BuildWithOlderConstructor(string name)
    {
        try
        {
            var manager = new AzureKeyVaultSecretManager(new CapturingLogger<AzureKeyVaultSecretManager>(_log), _rows[name], name);
            _resolved = GenericResult<ISecretManager>.Success(manager);
        }
        catch (Exception error)
        {
            _constructorError = error;
        }
    }

    // Why this is checked: without the secret in the thrown text, a result and a log without it would prove nothing.
    [Then("the host's credential type's error held {string}")]
    public static void HostTypeErrorHeld(string value) => TokenThrowsItsSecretCredentialType.Thrown.ShouldNotBeNull().ShouldContain(value);

    [Then("the command failed and states {string}")]
    public void CommandFailed(string text)
    {
        var ran = _ran.ShouldNotBeNull();
        ran.IsSuccess.ShouldBeFalse();
        Text(ran).ShouldContain(text);
    }

    [Then("the older constructor threw {string}")]
    public void OlderConstructorThrew(string kind) => _constructorError.ShouldNotBeNull().Message.ShouldContain(kind);

    [Then("the credential type {string} answers {string} to whether its error text can be shown")]
    public static void TypeAnswers(string name, string answer)
    {
        var type = AzureCredentialTypes.ByName(name);
        ReferenceEquals(type, AzureCredentialTypes.NotFound).ShouldBeFalse(name);
        type.ErrorTextCanBeShown.ShouldBe(string.Equals(answer, "yes", StringComparison.Ordinal));
    }

    [Then("a credential type that implements only the interface answers {string} to whether its error text can be shown")]
    public static void InterfaceOnlyAnswers(string answer)
        => ((IAzureCredentialType)new InterfaceOnlyCredentialType()).ErrorTextCanBeShown.ShouldBe(string.Equals(answer, "yes", StringComparison.Ordinal));

    private async Task<IGenericResult> Run(string command, CancellationToken cancellationToken)
    {
        var manager = Built();
        return command switch
        {
            "read" => await manager.Execute(GetSecretManagerCommand.Latest(container: null, secretKey: "Db"), cancellationToken),
            "set" => await manager.Execute(SetSecretManagerCommand.Create(container: null, secretKey: "Db", secretValue: "new-value"), cancellationToken),
            "delete" => await manager.Execute(DeleteSecretManagerCommand.SoftDelete(container: null, secretKey: "Db"), cancellationToken),
            "list" => await manager.Execute(ListSecretsManagerCommand.All(container: null), cancellationToken),
            "certificate" => await manager.Execute(GetCertificateManagerCommand.Latest(container: null, certificateName: "Cert"), cancellationToken),
            "batch" => await manager.ExecuteBatch([GetSecretManagerCommand.Latest(container: null, secretKey: "Db")], cancellationToken),
            _ => throw new InvalidOperationException($"The feature states a command these steps do not know: {command}"),
        };
    }
}
