using System.Collections.Generic;
using FastEndpoints;
using Fdw.Data.Abstractions;
using Fdw.Results;
using Fdw.Schema.Endpoints.Ddl;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Data;
using Fdw.Services.Data.Abstractions;
using FdwReferenceDdl.Endpoints;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceData.Endpoints.Tests;

/// <summary>
/// FDW-3714: the reference generate-ddl endpoint is the FDW base. It says which type the connection is and how to discover, and the base
/// takes the dialect from the connection's type: a type that is not registered or offers no dialect is refused with a client status and
/// nothing is discovered, and the discovery choices the request states reach the schema service. The endpoint names no engine.
/// </summary>
[Collection(nameof(FastEndpointsHostCollection))]
public sealed class GenerateDdlEndpointTests() : FastEndpointsUnitTests(typeof(GenerateDdlEndpoint))
{
    private readonly Mock<ISchemaInformationService> _schema = new();
    private readonly Mock<IConnectionConfigurationProvider> _configurations = new();

    private GenerateDdlEndpoint Endpoint() => Factory.Create<GenerateDdlEndpoint>(_schema.Object, _configurations.Object, NullLogger<GenerateDdlEndpoint>.Instance);

    private void ConfiguredAs(string implementation)
    {
        var configuration = new Mock<IConnectionImplementationConfiguration>();
        configuration.Setup(c => c.Implementation).Returns(implementation);
        _configurations
            .Setup(p => p.Get("Main", It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IConnectionImplementationConfiguration>.Success(configuration.Object));
    }

    private static GenerateDdlRequest Stated() => new()
    {
        Name = "Main",
        ExcludedSchemas = ["sys"],
        IncludeOnlySchemas = ["dbo"],
        DiscoverViews = false,
        DiscoverIndexes = true,
        DiscoverForeignKeys = true,
        DiscoverDescriptions = false,
    };

    [Theory]
    [InlineData("NoSuchEngine")]
    [InlineData("PostgreSql")]
    [InlineData("Sqlite")]
    [Trait("Priority", "P1")]
    [Trait("Category", "Api")]
    public async Task ATypeThatIsUnregisteredOrOffersNoDialectIsRefusedAndNothingIsDiscovered(string implementation)
    {
        ConfiguredAs(implementation);
        var endpoint = Endpoint();

        await endpoint.HandleAsync(Stated(), TestContext.Current.CancellationToken);

        endpoint.HttpContext.Response.StatusCode.ShouldBeInRange(400, 499);
        _schema.VerifyNoOtherCalls();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Api")]
    public async Task AConnectionWithNoConfigurationIsRefusedAndNothingIsDiscovered()
    {
        _configurations
            .Setup(p => p.Get("Main", It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IConnectionImplementationConfiguration>.Failure(Mock.Of<Fdw.Messages.IGenericMessage>()));
        var endpoint = Endpoint();

        await endpoint.HandleAsync(Stated(), TestContext.Current.CancellationToken);

        endpoint.HttpContext.Response.StatusCode.ShouldBeInRange(400, 499);
        _schema.VerifyNoOtherCalls();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Api")]
    public async Task ASqlServerConnectionIsDiscoveredWithTheChoicesTheRequestStatesAndAnswers200()
    {
        ConfiguredAs("MsSql");
        DataStoreDiscoveryOptions? given = null;
        _schema
            .Setup(s => s.DiscoverContainers("Main", It.IsAny<DataStoreDiscoveryOptions>(), It.IsAny<CancellationToken>()))
            .Callback<string, DataStoreDiscoveryOptions, CancellationToken>((_, options, _) => given = options)
            .ReturnsAsync(GenericResult<IReadOnlyList<IStorageContainer>>.Success([]));
        var endpoint = Endpoint();

        await endpoint.HandleAsync(Stated(), TestContext.Current.CancellationToken);

        endpoint.HttpContext.Response.StatusCode.ShouldBe(200);
        given.ShouldNotBeNull();
        given.ExcludedSchemas.ShouldBe(["sys"]);
        given.IncludeOnlySchemas.ShouldBe(["dbo"]);
        given.DiscoverViews.ShouldBeFalse();
        given.DiscoverIndexes.ShouldBeTrue();
    }
}
