using Fdw.Commands.Data;
using Fdw.Commands.Data.Abstractions;
using Fdw.Data;
using Fdw.Data.Abstractions;
using Fdw.Results;
using Fdw.Services.Abstractions;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Data.Caching;
using Fdw.Services.Data.Configuration;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fdw.Services.Data.Tests;

/// <summary>
/// FDW-8143: a list search reads the descriptions beside its domain's table, so the page <see cref="ConfigurationGateway"/> keeps for it is dropped by a write
/// to the descriptions, whether the read joins them or only tests that a row of them exists.
/// </summary>
[Collection(nameof(DataServiceTestCollection))]
public sealed class ConfigurationGatewayDescribedReadCacheTests
{
    private const string Store = "PlatformConfiguration";

    private static readonly DataStoreTarget DataSets = new(Store, "data", "DataSet");
    private static readonly DataStoreTarget Descriptions = new(Store, "catalog", "Description");

    private int _reads;

    [Theory]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    [InlineData("gathered join", "read 2")]
    [InlineData("related rows condition", "read 2")]
    [InlineData("neither", "read 1")]
    public async Task ADescriptionWriteDropsTheKeptPageOfAReadThatReadsDescriptions(string reads, string afterTheWrite)
    {
        var gateway = Gateway();
        var query = Query(reads);

        var first = await Page(gateway, query);
        var kept = await Page(gateway, query);
        gateway.InvalidateCachedResults(Descriptions);
        var after = await Page(gateway, query);

        first.ShouldBe("read 1");
        kept.ShouldBe("read 1");
        after.ShouldBe(afterTheWrite);
    }

    private static QueryCommand<string> Query(string reads) => reads switch
    {
        "gathered join" => new QueryCommand<string>
        {
            Joins =
            [
                new JoinExpression
                {
                    TargetContainerName = "Description",
                    JoinType = "Left",
                    JoinConditions = [("Id", "ThingId")],
                    Gathered = new GatheredRows { Alias = "OwnDescription", OrderField = "Ordinal", TextField = "Text" },
                },
            ],
        },
        "related rows condition" => new QueryCommand<string>
        {
            Filter = new FilterExpression { Root = new RelatedRowsFilter { TargetContainerName = "Description", KeyConditions = [("Id", "ThingId")] } },
        },
        _ => new QueryCommand<string>(),
    };

    private static async Task<string> Page(ConfigurationGateway gateway, IDataCommand query)
    {
        var read = await gateway.Execute<IEnumerable<string>>(query, DataSets, TestContext.Current.CancellationToken);
        read.IsSuccess.ShouldBeTrue(read.CurrentMessage);
        return read.Value!.Single();
    }

    // A gateway over a declared store that holds both containers, whose connection answers each read it is asked with the number of that read.
    private ConfigurationGateway Gateway()
    {
        var connection = new Mock<IDataConnection>();
        connection
            .Setup(c => c.Execute<IEnumerable<string>>(It.IsAny<IDataCommand>(), It.IsAny<IDataContainer>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => GenericResult<IEnumerable<string>>.Success([$"read {++_reads}"]));
        var connections = new Mock<IImplementationServiceProvider<IGenericConnection, IConnectionImplementationConfiguration>>();
        connections
            .Setup(f => f.Create(It.IsAny<IConnectionImplementationConfiguration>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IGenericConnection>.Success(connection.Object));
        var schema = new ConfigurationSchema
        {
            Connections = { new MsSqlConnectionConfiguration { Port = 1433, Encrypt = true, EnableConnectionPooling = true, MaxPoolSize = 100, Server = "localhost", DefaultSchema = "dbo", MaxSerialInsert = 1000, CommandTimeoutSeconds = 30, Name = Store, Implementation = "MsSql" } },
            DataStores =
            {
                new DataStoreImplementationConfiguration
                {
                    Id = Guid.NewGuid(),
                    Name = Store,
                    // Asked of the store kind, which also loads the assembly that registers it before the gateway looks the kind up.
                    Implementation = new MsSqlDataStoreType().Name,
                    Paths = [DeclaredPath("data", "DataSet"), DeclaredPath("catalog", "Description")],
                },
            },
        };

        return new ConfigurationGateway(
            Store,
            connections.Object,
            schema,
            NullLogger<ConfigurationGateway>.Instance,
            new DataGatewayResultCache(new MemoryCache(new MemoryCacheOptions()), NullLoggerFactory.Instance),
            new MainDataGatewayConfiguration { EnableCache = true });
    }

    private static DataPathConfiguration DeclaredPath(string path, string container) => new()
    {
        Id = Guid.NewGuid(),
        Name = path,
        Containers = [new DataContainerConfiguration { Id = Guid.NewGuid(), Name = container, TypeId = "Table", Fields = [] }],
    };
}
