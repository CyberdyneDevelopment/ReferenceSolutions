using Fdw.Commands.Data;
using Fdw.Data;
using Fdw.Data.Abstractions;
using Fdw.Services.Abstractions;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Configuration;
using Fdw.Services.Data;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Data.Configuration;
using Fdw.Services.Descriptions;
using Fdw.Services.Descriptions.Abstractions;
using Fdw.Services.Multitenancy.Abstractions;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.Bootstrap.Tests.RealSql;

/// <summary>
/// The data store row and the visibility groups on a real SQL Server, through the schema the api host ships (FDW-10790): the host declares every column and
/// container that the framework reads and writes for them.
/// </summary>
public sealed class DataStoreRowsTests(SettingRowsDatabase database) : IClassFixture<SettingRowsDatabase>
{
    private const string Store = "PlatformConfiguration";

    private readonly Mock<IAuthenticationContextAccessor> _caller = new();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("Priority", "P0")]
    [Trait("Category", "Configuration")]
    public async Task AStoreKeepsWhetherLineageMapsDrawIt(bool shown)
    {
        database.Require();
        SignIn(database.First);
        var gateway = database.Gateways(_caller.Object).Get(Store).Value.ShouldNotBeNull();
        var target = new DataStoreTarget(Store, "data", "DataStore");
        var id = Guid.CreateVersion7();
        var row = new DataStoreDomainConfiguration
        {
            Id = id, Name = $"store-{id:N}", Domain = "DataStore", Implementation = "MsSql", CreatedAt = DateTimeOffset.UtcNow, ShowInLineage = shown,
        };

        var written = await gateway.Execute<int>(new InsertCommand<DataStoreDomainConfiguration>(row), target, TestContext.Current.CancellationToken);
        written.IsSuccess.ShouldBeTrue(written.CurrentMessage);

        var query = new QueryCommand<DataStoreDomainConfiguration>
        {
            Filter = new FilterExpression
            {
                Root = new FilterCondition { PropertyName = nameof(DataStoreDomainConfiguration.Id), Operator = FilterOperators.ByName("Equal"), Value = id },
            },
        };
        var read = await gateway.Execute<IEnumerable<DataStoreDomainConfiguration>>(query, target, TestContext.Current.CancellationToken);

        read.IsSuccess.ShouldBeTrue(read.CurrentMessage);
        read.Value.ShouldNotBeNull().ShouldHaveSingleItem().ShowInLineage.ShouldBe(shown);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Configuration")]
    public async Task ASetOfOrganizationsHasOneVisibilityGroup()
    {
        database.Require();
        SignIn(database.First);
        var stores = Stores(database.Gateways(_caller.Object));
        Guid[] organizations = [database.First.OrganizationId, Guid.CreateVersion7()];

        var made = await stores.VisibilityGroupOf(organizations, TestContext.Current.CancellationToken);
        made.IsSuccess.ShouldBeTrue(made.CurrentMessage);
        made.Value.ShouldNotBeNull();

        var again = await stores.VisibilityGroupOf([organizations[1], organizations[0]], TestContext.Current.CancellationToken);
        again.IsSuccess.ShouldBeTrue(again.CurrentMessage);
        again.Value.ShouldBe(made.Value);

        var seeing = await stores.OrganizationsSeeing(made.Value, TestContext.Current.CancellationToken);
        seeing.IsSuccess.ShouldBeTrue(seeing.CurrentMessage);
        seeing.Value.ShouldNotBeNull().ShouldBe(organizations, ignoreOrder: true);
    }

    private void SignIn(SettingTenant tenant)
    {
        var context = new Mock<IAuthenticationContext>();
        context.SetupGet(c => c.IsAuthenticated).Returns(true);
        context.SetupGet(c => c.UserId).Returns(tenant.UserId.ToString("D"));
        context.SetupGet(c => c.ActiveTenantId).Returns(tenant.Id);
        _caller.SetupGet(c => c.Current).Returns(context.Object);
    }

    private DataStoreConfigurationProvider Stores(IConfigurationGatewayProvider gateways) => new(
        NullLogger<DataStoreConfigurationProvider>.Instance, gateways, Store, "data", "DataStore",
        new UnavailablePlacement(), _caller.Object, new Mock<ICrossTenantChangePolicy>(MockBehavior.Strict).Object,
        new Mock<IDescriptionWriter>(MockBehavior.Strict).Object, new Mock<IDescriptionReader>(MockBehavior.Strict).Object,
        new Mock<IDescriptionQueries>(MockBehavior.Strict).Object,
        new Lazy<ICitedConfigurations>(() => new Mock<ICitedConfigurations>(MockBehavior.Strict).Object),
        new Lazy<Fdw.Services.Connections.Abstractions.IConnectionPurposeGate>(() => new Mock<Fdw.Services.Connections.Abstractions.IConnectionPurposeGate>(MockBehavior.Strict).Object));
}
