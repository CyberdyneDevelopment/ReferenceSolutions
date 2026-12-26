using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Abstractions;
using Fdw.Configuration;
using Fdw.Results;
using Fdw.Services.Abstractions;
using Fdw.Services.Connections;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Connections.Http;
using Fdw.Services.Data.Configuration;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.SecretManagers.Abstractions;
using Microsoft.Extensions.Logging.Abstractions;
using Reqnroll;

namespace FdwReferenceConnections.Http.Tests.Steps;

/// <summary>
/// The steps of HttpConnectionSlotValues.feature (FDW-8433): the save goes through the Http type's endpoint behaviour, and the build through the
/// connection provider with the Http kind's own provider and factory.
/// </summary>
/// <remarks>The scenarios set a placeholder variable, which is process-wide, so the feature does not run beside others.</remarks>
[Binding]
internal sealed class HttpConnectionSlotValuesSteps : IDisposable
{
    private const string Variable = "ports__web";

    // The variable a scenario may set, with its value before the scenario: what Dispose puts back.
    private readonly (string Name, string? Value) _before = (Variable, Environment.GetEnvironmentVariable(Variable));
    private IGenericResult<IConnectionImplementationConfiguration>? _saved;
    private HttpConnectionConfiguration? _stored;
    private IGenericResult<IGenericConnection>? _built;

    public HttpConnectionSlotValuesSteps() => Environment.SetEnvironmentVariable(Variable, null);

    public void Dispose() => Environment.SetEnvironmentVariable(_before.Name, _before.Value);

    [Given("the environment states {string} as {string}")]
    public void EnvironmentStates(string name, string value)
    {
        name.ShouldBe(_before.Name);
        Environment.SetEnvironmentVariable(name, value);
    }

    [When("a client sends an HTTP connection with the address {string}")]
    public void Send(string address)
    {
        using var body = JsonDocument.Parse(JsonSerializer.Serialize(new
        {
            baseUrl = address,
            protocol = "Rest",
            authenticationType = "None",
            lifetime = "Scoped",
        }));
        _saved = new HttpConnectionType().EndpointBehavior.Bind(body.RootElement.Clone(), NullLogger.Instance);
    }

    [Then("the connection is accepted with the address {string}")]
    public void Accepted(string address)
    {
        var saved = _saved.ShouldNotBeNull();
        saved.IsSuccess.ShouldBeTrue(saved.CurrentMessage);
        saved.Value.ShouldBeOfType<HttpConnectionConfiguration>().BaseUrl.ShouldBe(address);
    }

    [Then("the connection is refused saying {string}")]
    public void Refused(string text)
    {
        var saved = _saved.ShouldNotBeNull();
        saved.IsFailure.ShouldBeTrue();
        saved.CurrentMessage.ShouldNotBeNull().ShouldContain(text);
    }

    [Given("a stored HTTP connection {string} with the address {string}")]
    public void Stored(string name, string address)
        => _stored = new HttpConnectionConfiguration
        {
            Id = Guid.CreateVersion7(),
            Name = name,
            Domain = "Connection",
            Implementation = "Http",
            BaseUrl = address,
            Protocol = "Rest",
            AuthenticationType = "None",
            Lifetime = "Scoped",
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

        var factory = new HttpConnectionFactory(
            NullLogger<HttpConnectionFactory>.Instance, new NewClients(), NullLoggerFactory.Instance, new AllowEveryAddress()) { DefaultTimeoutSeconds = 100 };
        var purposes = new Mock<IConnectionPurposeGate>();
        purposes.Setup(gate => gate.Admit(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(GenericResult.Success());
        purposes.Setup(gate => gate.AdmitOwnData(It.IsAny<Guid>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>())).ReturnsAsync(GenericResult.Success());
        var connections = new ConnectionProvider(disabled.Object, purposes.Object, NullLogger<ConnectionProvider>.Instance, new SlotValues());
        connections.Register(rows.Object).IsSuccess.ShouldBeTrue();
        connections.Register("Http", () => new HttpConnectionProvider(factory, new Mock<ISecretManagerProvider>(MockBehavior.Strict).Object, new AuthenticationContextAccessor()))
            .IsSuccess.ShouldBeTrue();

        _built = await connections.Get(name, CancellationToken.None);
    }

    [Then("the connection's address is {string}")]
    public void BuiltAddress(string address)
    {
        var built = _built.ShouldNotBeNull();
        built.IsSuccess.ShouldBeTrue(built.CurrentMessage);
        built.Value.ShouldBeOfType<HttpConnection>().BaseUrl.ShouldBe(address);
    }

    [Then("the stored row still states the address {string}")]
    public void StoredStill(string address) => Row().BaseUrl.ShouldBe(address);

    private HttpConnectionConfiguration Row() => _stored ?? throw new InvalidOperationException("The scenario states no row.");

    private sealed class NewClients : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new();
    }
}
