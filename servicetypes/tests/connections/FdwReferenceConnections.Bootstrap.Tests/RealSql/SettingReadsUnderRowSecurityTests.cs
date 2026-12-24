using Fdw.Results;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Authorization.Abstractions;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Descriptions;
using Fdw.Services.Descriptions.Abstractions;
using Fdw.Services.Settings;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.Bootstrap.Tests.RealSql;

/// <summary>
/// The reads of one named setting on a real SQL Server with row security on the setting tables (FDW-10475). Two tenants each hold rows of the same setting,
/// and each tenant's member reads their own values and never the other's.
/// </summary>
public sealed class SettingReadsUnderRowSecurityTests(SettingRowsDatabase database) : IClassFixture<SettingRowsDatabase>
{
    private const string Setting = SettingRowsDatabase.Setting;

    private readonly Mock<IAuthenticationContextAccessor> _caller = new();

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task EachTenantsMemberReadsTheirOwnTenantValue()
    {
        database.Require();
        var gateways = database.Gateways(_caller.Object);

        foreach (var tenant in new[] { database.First, database.Second })
        {
            SignIn(tenant);
            var scope = SettingScope.ForTenant(tenant.Id);

            await Reads(gateways, scope, tenant.TenantValue);
            (await Effective(gateways, tenant.Id, null)).ShouldBe(tenant.TenantValue);
        }
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task EachTenantsMemberReadsTheirOwnOrganizationValue()
    {
        database.Require();
        var gateways = database.Gateways(_caller.Object);

        foreach (var tenant in new[] { database.First, database.Second })
        {
            SignIn(tenant);

            await Reads(gateways, SettingScope.ForOrganization(tenant.OrganizationId), tenant.OrganizationValue);
        }
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task EachTenantsMemberReadsTheirOwnRoleValue()
    {
        database.Require();
        var gateways = database.Gateways(_caller.Object);

        foreach (var tenant in new[] { database.First, database.Second })
        {
            SignIn(tenant);

            (await Effective(gateways, tenant.Id, SettingRowsDatabase.Role)).ShouldBe(tenant.RoleValue);
        }
    }

    // Asked for the other tenant's values, a member is answered as if that tenant held no row. The second tenant reads first, so its answers are cached.
    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task AMemberNeverReadsTheOtherTenantsRows()
    {
        database.Require();
        var gateways = database.Gateways(_caller.Object);
        var other = database.Second;
        SignIn(other);
        await Reads(gateways, SettingScope.ForTenant(other.Id), other.TenantValue);
        (await Effective(gateways, other.Id, SettingRowsDatabase.Role)).ShouldBe(other.RoleValue);

        SignIn(database.First);

        await Reads(gateways, SettingScope.ForTenant(other.Id), SettingRowsDatabase.PlatformValue);
        await Reads(gateways, SettingScope.ForOrganization(other.OrganizationId), SettingRowsDatabase.PlatformValue);
        (await Effective(gateways, other.Id, SettingRowsDatabase.Role)).ShouldBe(SettingRowsDatabase.PlatformValue);
    }

    private void SignIn(SettingTenant tenant)
    {
        var context = new Mock<IAuthenticationContext>();
        context.SetupGet(c => c.IsAuthenticated).Returns(true);
        context.SetupGet(c => c.UserId).Returns(tenant.UserId.ToString("D"));
        context.SetupGet(c => c.ActiveTenantId).Returns(tenant.Id);
        _caller.SetupGet(c => c.Current).Returns(context.Object);
    }

    // Both reads of one named setting at a scope: the single one and the list of named ones.
    private async Task Reads(IConfigurationGatewayProvider gateways, SettingScope scope, string expected)
    {
        var settings = Inherited(gateways);

        var one = await settings.Get(scope, Setting, TestContext.Current.CancellationToken);
        var named = await settings.InForce(scope, [Setting], TestContext.Current.CancellationToken);

        one.IsSuccess.ShouldBeTrue(one.CurrentMessage);
        one.Value.ShouldNotBeNull().Value.ShouldBe(expected);
        named.IsSuccess.ShouldBeTrue(named.CurrentMessage);
        named.Value.ShouldNotBeNull().ShouldHaveSingleItem().Value.ShouldBe(expected);
    }

    private async Task<string> Effective(IConfigurationGatewayProvider gateways, Guid tenantId, string? role)
    {
        var provider = new DefaultEffectiveSettingsProvider(
            Server(gateways), Tenants(gateways), Roles(gateways), NullLogger<DefaultEffectiveSettingsProvider>.Instance);

        var read = await provider.Read<string>(Setting, tenantId, role, TestContext.Current.CancellationToken);

        read.IsSuccess.ShouldBeTrue(read.CurrentMessage);
        read.Value.ShouldNotBeNull().TryGetValue(out var value).ShouldBeTrue();
        return value;
    }

    private InheritedSettings Inherited(IConfigurationGatewayProvider gateways)
    {
        var organizations = new Mock<IOrganizationScope>();
        foreach (var tenant in new[] { database.First, database.Second })
        {
            organizations.Setup(s => s.TenantOf(It.IsAny<string>(), tenant.OrganizationId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(GenericResult<Guid>.Success(tenant.Id));
        }

        var descriptions = new Mock<IDescriptionReader>();
        descriptions.Setup(r => r.ReadMany(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IReadOnlyDictionary<Guid, DescriptionEntry>>.Success(new Dictionary<Guid, DescriptionEntry>()));

        return new InheritedSettings(
            Server(gateways), Tenants(gateways), Organizations(gateways), organizations.Object, descriptions.Object, NullLogger<InheritedSettings>.Instance);
    }

    private static ServerSettingConfigurationProvider Server(IConfigurationGatewayProvider gateways)
    {
        var settings = new ServerSettingConfigurationProvider(
            NullLogger<ServerSettingConfigurationProvider>.Instance, gateways, "PlatformConfiguration", "settings", "ServerSetting",
            new Lazy<IDescriptionWriter>(() => new Mock<IDescriptionWriter>(MockBehavior.Strict).Object),
            new Lazy<IDescriptionQueries>(() => new Mock<IDescriptionQueries>(MockBehavior.Strict).Object));
        settings.Register("ServerSetting", new ServerSettingImplementationConfigurationProvider(
            NullLogger<ServerSettingImplementationConfigurationProvider>.Instance, gateways, "PlatformConfiguration", "settings", "ServerSettingConfiguration"));
        return settings;
    }

    private static TenantSettingConfigurationProvider Tenants(IConfigurationGatewayProvider gateways)
    {
        var settings = new TenantSettingConfigurationProvider(
            NullLogger<TenantSettingConfigurationProvider>.Instance, gateways, "PlatformConfiguration", "settings", "TenantSetting");
        settings.Register("TenantSetting", new TenantSettingImplementationConfigurationProvider(
            NullLogger<TenantSettingImplementationConfigurationProvider>.Instance, gateways, "PlatformConfiguration", "settings", "TenantSettingConfiguration"));
        return settings;
    }

    private static OrganizationSettingConfigurationProvider Organizations(IConfigurationGatewayProvider gateways)
    {
        var settings = new OrganizationSettingConfigurationProvider(
            NullLogger<OrganizationSettingConfigurationProvider>.Instance, gateways, "PlatformConfiguration", "settings", "OrganizationSetting");
        settings.Register("OrganizationSetting", new OrganizationSettingImplementationConfigurationProvider(
            NullLogger<OrganizationSettingImplementationConfigurationProvider>.Instance, gateways, "PlatformConfiguration", "settings", "OrganizationSettingConfiguration"));
        return settings;
    }

    private static RoleSettingConfigurationProvider Roles(IConfigurationGatewayProvider gateways)
    {
        var settings = new RoleSettingConfigurationProvider(
            NullLogger<RoleSettingConfigurationProvider>.Instance, gateways, "PlatformConfiguration", "settings", "RoleSetting");
        settings.Register("RoleSetting", new RoleSettingImplementationConfigurationProvider(
            NullLogger<RoleSettingImplementationConfigurationProvider>.Instance, gateways, "PlatformConfiguration", "settings", "RoleSettingConfiguration"));
        return settings;
    }
}
