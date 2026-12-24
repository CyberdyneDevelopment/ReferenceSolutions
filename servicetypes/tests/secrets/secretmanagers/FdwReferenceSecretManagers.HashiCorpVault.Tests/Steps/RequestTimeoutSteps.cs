using System.Diagnostics;
using System.Text.Json.Nodes;
using Fdw.Results;
using Fdw.Services.Abstractions;
using Fdw.Services.Settings;
using Fdw.Services.SecretManagers;
using Fdw.Services.SecretManagers.Abstractions;
using Fdw.Services.SecretManagers.Commands;
using Fdw.ServiceTypes;
using FdwReferenceSecretManagers.HashiCorpVault.Configuration;
using FdwReferenceSecretManagers.HashiCorpVault.Registration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Reqnroll;

namespace FdwReferenceSecretManagers.HashiCorpVault.Tests.Steps;

/// <summary>The steps of RequestTimeout.feature (FDW-8562).</summary>
/// <remarks>A host's change of a default is kept for the whole process, so the feature does not run beside others and puts the default back.</remarks>
[Binding]
internal sealed class RequestTimeoutSteps : IDisposable
{
    private const string Field = nameof(HashiCorpVaultConfiguration.RequestTimeoutSeconds);

    private readonly HashiCorpVaultSecretManagerType _type = new();
    private readonly StubVault _vault = new();
    private readonly StubHttpClients _clients;
    private readonly Lazy<IDomainServiceProvider<ISecretManager, ISecretManagerImplementationConfiguration>> _secretManagers;
    private bool _defaultChanged;
    private IHost? _host;
    private IHashiCorpVaultSecretManagerFactory? _factory;
    private IGenericResult<IHostApplicationBuilder>? _registered;
    private HashiCorpVaultConfiguration? _row;
    private IGenericResult<ISecretManager>? _built;
    private IGenericResult<SecretValue>? _read;
    private OperationCanceledException? _cancel;
    private TimeSpan _took;
    private JsonObject? _created;

    public RequestTimeoutSteps()
    {
        _clients = new StubHttpClients(_vault);

        // The secret manager that holds this one's login token.
        var login = new Mock<ISecretManager>();
        login.Setup(m => m.Execute(It.IsAny<ISecretManagerCommand<SecretValue>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => GenericResult<SecretValue>.Success(new SecretValue("token", "stub-token")));
        var managers = new Mock<IDomainServiceProvider<ISecretManager, ISecretManagerImplementationConfiguration>>();
        managers.Setup(m => m.Get("Login", It.IsAny<CancellationToken>())).ReturnsAsync(GenericResult<ISecretManager>.Success(login.Object));
        _secretManagers = new(() => managers.Object);
    }

    public void Dispose()
    {
        if (_defaultChanged)
            ServiceTypeDefaults.Override(_type, Field, _type.DeclaredDefaults[Field]);

        _host?.Dispose();
        _clients.Dispose();
    }

    [Given("a host that registers the HashiCorp Vault type")]
    public void HostRegisters()
    {
        Register().IsSuccess.ShouldBeTrue(Text(_registered));
        _factory = _host.ShouldNotBeNull().Services.GetRequiredService<IHashiCorpVaultSecretManagerFactory>();
    }

    [Given("a host that changes the default request timeout to {int} seconds and registers the HashiCorp Vault type")]
    public void HostChangesAndRegisters(int seconds)
    {
        ChangeDefault(seconds);
        HostRegisters();
    }

    [Given("a factory that is built without the HashiCorp Vault type")]
    public void FactoryWithoutType()
        => _factory = new HashiCorpVaultSecretManagerFactory(NullLoggerFactory.Instance, _clients, _secretManagers);

    [Given("a Vault that never answers")]
    public void VaultNeverAnswers() => _vault.Value = null;

    [Given("a Vault that answers {string}")]
    public void VaultAnswers(string value) => _vault.Value = value;

    [Given("a secret manager row with a request timeout of {int} seconds")]
    public void RowWithTimeout(int seconds) => _row = Row(seconds);

    [Given("a secret manager row with no request timeout")]
    public void RowWithoutTimeout() => _row = Row(null);

    [When("a host changes the default request timeout to {int} seconds and registers the HashiCorp Vault type")]
    public void WhenHostChangesAndRegisters(int seconds)
    {
        ChangeDefault(seconds);
        Register();
    }

    [When("the secret manager is built")]
    public void Build() => _built = Build(_row.ShouldNotBeNull());

    [When("a secret manager with a request timeout of {int} seconds and one with {int} seconds are built")]
    public void BuildTwo(int first, int second)
    {
        Build(Row(first)).IsSuccess.ShouldBeTrue();
        Build(Row(second)).IsSuccess.ShouldBeTrue();
    }

    // The step a create request goes through, with nothing stated. It reads no server setting here, so asking for one fails the scenario.
    [When("a secret manager is created with no request timeout")]
    public async Task CreateRow()
    {
        var filled = await ConfigurationCreateDefaults.Fill(
            new JsonObject(), typeof(HashiCorpVaultConfiguration), _type, _ => false,
            new Lazy<IEffectiveSettingsProvider>(() => throw new InvalidOperationException("No server setting is read here.")),
            tenantId: null, "secret manager", "Vault", NullLogger.Instance, CancellationToken.None);
        filled.IsSuccess.ShouldBeTrue(Text(filled));
        _created = filled.Value;
    }

    [When("its secret is read")]
    public async Task Read() => await Read(CancellationToken.None);

    [When("its secret is read and the caller cancels")]
    public async Task ReadAndCancel()
    {
        using var caller = new CancellationTokenSource();
        var read = Read(caller.Token);

        // Why wait for the request: the cancel must end a call that has started, not one that never began.
        await _vault.Asked.Task.WaitAsync(TimeSpan.FromSeconds(30));
        await caller.CancelAsync();
        await read;
    }

    [Then("the read fails with {string} in less than {int} seconds")]
    public void ReadFails(string code, int seconds)
    {
        _cancel.ShouldBeNull();
        var read = _read.ShouldNotBeNull();
        read.IsSuccess.ShouldBeFalse();
        read.Messages.Select(message => message.Code).ShouldContain(code);
        _took.ShouldBeLessThan(TimeSpan.FromSeconds(seconds));
    }

    [Then("the read answers {string}")]
    public void ReadAnswers(string value)
    {
        var read = _read.ShouldNotBeNull();
        read.IsSuccess.ShouldBeTrue(Text(read));
        read.Value.ShouldNotBeNull().GetStringValue().ShouldBe(value);
    }

    [Then("the read is cancelled in less than {int} seconds")]
    public void ReadCancelled(int seconds)
    {
        _cancel.ShouldNotBeNull();
        _read.ShouldBeNull();
        _took.ShouldBeLessThan(TimeSpan.FromSeconds(seconds));
    }

    [Then("the created row states no request timeout")]
    public void CreatedRowStatesNone()
        => _created.ShouldNotBeNull().Select(member => member.Key).ShouldNotContain(key => string.Equals(key, Field, StringComparison.OrdinalIgnoreCase));

    [Then("the client it used has a timeout of {int} seconds")]
    public void ClientTimeout(int seconds) => _clients.Given.ShouldHaveSingleItem().Client.Timeout.ShouldBe(TimeSpan.FromSeconds(seconds));

    [Then("their clients have timeouts of {int} and {int} seconds")]
    public void ClientTimeouts(int first, int second)
        => _clients.Given.Select(given => given.Client.Timeout).ShouldBe(new[] { TimeSpan.FromSeconds(first), TimeSpan.FromSeconds(second) });

    [Then("the client is the Vault client the type registers")]
    public void ClientName() => _clients.Given.ShouldHaveSingleItem().Name.ShouldBe(VaultHttpClient.Name);

    [Then("it is refused with {string}")]
    public void Refused(string code)
    {
        var built = _built.ShouldNotBeNull();
        built.IsSuccess.ShouldBeFalse();
        built.Messages.Select(message => message.Code).ShouldContain(code);
    }

    [Then("the registration is refused with {string}")]
    public void RegistrationRefused(string code)
    {
        var registered = _registered.ShouldNotBeNull();
        registered.IsSuccess.ShouldBeFalse();
        registered.Messages.Select(message => message.Code).ShouldContain(code);
    }

    private static string Text(IGenericResult? result)
        => string.Join(" | ", result.ShouldNotBeNull().Messages.Select(message => $"{message.Code} {message.Message}"));

    private static HashiCorpVaultConfiguration Row(int? seconds)
        => new()
        {
            Id = Guid.CreateVersion7(),
            Name = "Vault",
            Domain = "SecretManager",
            Address = "https://vault.example",
            Engine = "KeyValue",
            Mount = "secret",
            AuthMethod = "Token",
            AuthSecretManagerName = "Login",
            AuthSecretKeyName = "token",
            RequestTimeoutSeconds = seconds,
        };

    private void ChangeDefault(int seconds)
    {
        _defaultChanged = true;
        ServiceTypeDefaults.Override(_type, Field, seconds);
    }

    // The type's real registration. Only what leaves the process is replaced: the client factory, after it, so that its clients call the stub, and the
    // provider of the login token, before it, because the registration adds that one only when there is none.
    private IGenericResult<IHostApplicationBuilder> Register()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddSingleton(_secretManagers);
        _registered = _type.Register(builder, NullLoggerFactory.Instance, force: true);
        if (_registered.IsSuccess)
        {
            builder.Services.AddSingleton<IHttpClientFactory>(_clients);
            _host = builder.Build();
        }

        return _registered;
    }

    private IGenericResult<ISecretManager> Build(HashiCorpVaultConfiguration row) => _factory.ShouldNotBeNull().Create(row);

    private async Task Read(CancellationToken cancellationToken)
    {
        Build();
        var manager = _built.ShouldNotBeNull();
        manager.IsSuccess.ShouldBeTrue(Text(manager));
        var watch = Stopwatch.StartNew();
        try
        {
            _read = await manager.Value.ShouldNotBeNull()
                .Execute<SecretValue>(GetSecretManagerCommand.Latest(container: null, secretKey: "Db"), cancellationToken);
        }
        catch (OperationCanceledException cancel)
        {
            _cancel = cancel;
        }
        finally
        {
            _took = watch.Elapsed;
        }
    }
}
