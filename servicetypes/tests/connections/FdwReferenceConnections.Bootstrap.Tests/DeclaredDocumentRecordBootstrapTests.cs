using Fdw.Data.Abstractions;
using Fdw.Documents.Records.Abstractions;
using Fdw.Results;
using Fdw.Services.Abstractions;
using Fdw.Services.Connections;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Connections.Configuration;
using Fdw.Services.Data;
using Fdw.Services.Results;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;
using Xunit;

namespace FdwReferenceConnections.Bootstrap.Tests;

/// <summary>
/// Document records on a declared connection, through a host's own registration (FDW-10425): the shipped reference-api schema, the real connection kinds, and no
/// stored connection. A SQL Server connection is built and never opened.
/// </summary>
[Collection("ConfigurationGatewayTypes.SchemaFileName")]
[Trait("Category", "Security")]
public sealed class DeclaredDocumentRecordBootstrapTests : IDisposable
{
    private const string Declared = "PlatformConfiguration";

    private static readonly Guid Organization = new("44444444-0000-0000-0000-000000010425");
    private static readonly Guid GrantId = new("55555555-0000-0000-0000-000000010425");

    private readonly string _shippedSchema = ConfigurationGatewayTypes.SchemaFileName;
    private readonly string _schema = Path.Combine(Path.GetTempPath(), $"schema-fdw10425-{Guid.NewGuid():N}.json");
    private readonly Mock<IConnectionConfigurationProvider> _stored = new(MockBehavior.Strict);
    private readonly Mock<IConnectionAssignmentConfigurationProvider> _assignments = new();
    private readonly Mock<IConnectionGrantConfigurationProvider> _grants = new();

    public DeclaredDocumentRecordBootstrapTests()
    {
        _stored.Setup(stored => stored.Get(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<ConfigurationReadOptions>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IConnectionImplementationConfiguration>.Success(null!));
        _stored.Setup(stored => stored.Get(It.IsAny<int>(), It.IsAny<ConfigurationReadOptions>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IReadOnlyList<IConnectionImplementationConfiguration>>.Success([]));

        ConnectionAssignmentImplementationConfiguration[] assigned = [new() { OrganizationId = Organization, Purpose = "DocumentRecords", GrantId = GrantId }];
        _assignments.Setup(assignments => assignments.Find(It.IsAny<Func<ConnectionAssignmentImplementationConfiguration, bool>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<ConnectionAssignmentImplementationConfiguration, bool> predicate, CancellationToken _) =>
                Task.FromResult(GenericResult<IReadOnlyList<ConnectionAssignmentImplementationConfiguration>>.Success([.. assigned.Where(predicate)])));
        _grants.Setup(grants => grants.Get(GrantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IConnectionGrantImplementationConfiguration>.Success(
                new ConnectionGrantImplementationConfiguration { Id = GrantId, ConnectionName = Declared, Purpose = "DocumentRecords" }));
    }

    public void Dispose()
    {
        ConfigurationGatewayTypes.SchemaFileName = _shippedSchema;
        File.Delete(_schema);
    }

    // Registers the connection kinds and the configuration gateways as a host does, with the purposes given.
    private (IGenericResult Registered, ServiceProvider Services) Boot(string purposes)
    {
        const string Roles = "\"ConnectionRoles\": {";
        var shipped = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Schemas", "reference-api.configurationSchema.json"));
        shipped.ShouldContain(Roles);
        File.WriteAllText(_schema, shipped
            .Replace(Roles, purposes + Roles, StringComparison.Ordinal)
            .Replace("${databases__devConfigurationDb}", "bootstrap_configuration", StringComparison.Ordinal)
            .Replace("${databases__devAuthDb}", "bootstrap_auth", StringComparison.Ordinal));

        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddLogging();
        // Each kind is forced: an option registers once per process.
        foreach (var kind in ConnectionTypes.All().Values)
            kind.Register(builder, NullLoggerFactory.Instance, force: true).IsSuccess.ShouldBeTrue(kind.Name);
        var kinds = ConnectionTypes.Register(builder, NullLoggerFactory.Instance, force: true);
        kinds.IsSuccess.ShouldBeTrue(kinds.CurrentMessage);

        ConfigurationGatewayTypes.SchemaFileName = _schema;
        var registered = ConfigurationGatewayTypes.Register(builder, NullLoggerFactory.Instance, force: true);

        // The rows of the configuration database.
        builder.Services.AddSingleton(_stored.Object);
        builder.Services.AddSingleton(_assignments.Object);
        builder.Services.AddSingleton(_grants.Object);
        builder.Services.AddSingleton(new Mock<IConnectionDisabledStates>(MockBehavior.Strict).Object);
        builder.Services.AddSingleton(new Mock<ICitedConfigurations>(MockBehavior.Strict).Object);
        return (registered, builder.Services.BuildServiceProvider());
    }

    private static string Listing(string connectionName) => $$"""
        "ConnectionPurposes": { "DocumentRecords": [ "{{connectionName}}" ] },
        """;

    [Theory]
    [Trait("Priority", "P0")]
    [InlineData("Elsewhere", "DATA-61151")]
    [InlineData("AuthDb", "DATA-61152")]
    public void AHostThatListsAnUndeclaredOrTheSignInConnectionStopsAtItsRegistration(string listed, string code)
    {
        var (registered, services) = Boot(Listing(listed));
        using var _ = services;

        registered.IsFailure.ShouldBeTrue();
        registered.FirstFailureMessage().ShouldNotBeNull().Message.Code.ShouldBe(code);
    }

    [Fact]
    [Trait("Priority", "P0")]
    public async Task AnOrganizationsRecordsGoToTheDeclaredConnectionTheHostLists()
    {
        var (registered, services) = Boot(Listing(Declared));
        using var _ = services;
        registered.IsSuccess.ShouldBeTrue(registered.CurrentMessage);

        var store = await services.GetRequiredService<IDocumentRecordStores>().For(Organization, TestContext.Current.CancellationToken);

        store.IsSuccess.ShouldBeTrue(store.CurrentMessage);
        store.Value.ShouldNotBeNull();
        _stored.VerifyNoOtherCalls();
    }

    [Fact]
    [Trait("Priority", "P0")]
    public async Task AnOrganizationsRecordsAreRefusedOnADeclaredConnectionTheHostDoesNotList()
    {
        var (registered, services) = Boot(string.Empty);
        using var _ = services;
        registered.IsSuccess.ShouldBeTrue(registered.CurrentMessage);

        var store = await services.GetRequiredService<IDocumentRecordStores>().For(Organization, TestContext.Current.CancellationToken);

        store.IsFailure.ShouldBeTrue();
        store.FirstFailureMessage().ShouldNotBeNull().Message.Code.ShouldBe("DATA-101031");
        _stored.VerifyNoOtherCalls();
    }

    // Queries, data sets, pipelines and scripts open a connection by one of these providers.
    [Fact]
    [Trait("Priority", "P0")]
    public async Task ADeclaredConnectionTheHostListsIsInNoListAndIsNotFoundByName()
    {
        var token = TestContext.Current.CancellationToken;
        var (registered, services) = Boot(Listing(Declared));
        using var _ = services;
        registered.IsSuccess.ShouldBeTrue(registered.CurrentMessage);
        var connections = services.GetRequiredService<IConnectionProvider>();

        NotFound(await connections.Get(Declared, token));
        NotFound(await services.GetRequiredService<IDataConnectionProvider>().Get(Declared, token));
        NotFound(await services.GetRequiredService<IDocumentRecordConnectionProvider>().Get(Declared, token));
        var listed = await connections.Get(token);

        listed.IsSuccess.ShouldBeTrue(listed.CurrentMessage);
        listed.Value.ShouldNotBeNull().ShouldBeEmpty();
        _stored.Verify(
            stored => stored.Get(Declared, It.IsAny<int>(), It.IsAny<ConfigurationReadOptions>(), It.IsAny<CancellationToken>()), Times.Exactly(3));
    }

    private static void NotFound(IGenericResult result)
    {
        result.IsFailure.ShouldBeTrue();
        result.FirstFailureMessage().ShouldNotBeNull().Message.Code.ShouldBe(ServicesResultCodes.ByName("ConfigurationNotFound").Code);
    }
}
