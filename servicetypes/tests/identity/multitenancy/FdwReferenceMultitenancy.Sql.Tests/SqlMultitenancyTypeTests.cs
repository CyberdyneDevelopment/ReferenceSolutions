using Fdw.Services.Multitenancy.Configuration;
using Microsoft.Extensions.Hosting;
using Fdw.Commands.Data;
using Fdw.Commands.Data.Abstractions;
using Fdw.Results;
using Fdw.Services.Data.Abstractions;
using FdwReferenceMultitenancy.Sql.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Fdw.Services.Multitenancy;
using FdwReferenceMultitenancy.Sql.Registration;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Configuration;
using Fdw.Services.Workspaces;
using Fdw.Services.Multitenancy.Abstractions;
using Fdw.Services.Settings;

namespace FdwReferenceMultitenancy.Sql.Tests;

/// <summary>
/// Proves <see cref="SqlMultitenancyType"/>'s <see cref="SqlTenantConfiguration"/> resolution reads
/// <c>settings.SqlTenantProviderConfiguration</c> through <see cref="IConfigurationGateway"/> at
/// <see cref="SqlMultitenancyType.Initialize"/> (post-Build fail-fast) — never from
/// <c>IConfiguration</c> "TenantProviders" — and fails loud, naming
/// <c>settings.SqlTenantProviderConfiguration</c>, when the row is absent.
/// </summary>
[Trait("Priority", "P0")]
[Trait("Category", "DataIntegrity")]
public class SqlMultitenancyTypeTests
{
    // A stub rather than the real provider: these fixtures are about the constructor shape, not
    // about how a gateway is supplied.
    private sealed class StubGatewayProvider(IDataGateway gateway) : IDataGatewayProvider
    {
        public IDataGateway ByName(string name) => gateway;
    }

    [Fact]
    public void InitializeWithOneRowPopulatesSqlTenantConfiguration()
    {
        var row = new SqlTenantConfiguration
        {
            Id = Guid.NewGuid(),
            Name = "DefaultTenants",
            DataStoreName = "ConfigurationDb",
            PathName = "tenant",
            TenantsTableName = "Tenants",
            TenantFeaturesTableName = "TenantFeatures",
            TenantRolesTableName = "TenantRoles",
            UserTenantsTableName = "UserTenants"
        };
        var host = BuildHost(MockGatewayReturning(row));
        var option = new SqlMultitenancyType();

        // Asserted as a result, not only as "does not throw": Initialize ends by building the organization domain provider and asking whether its
        // attach was accepted (FDW-8314), which needs the tenant row this body has just read through the domain it attached the Sql implementation to.
        var initialized = option.Initialize(host, null);
        initialized.IsSuccess.ShouldBeTrue(initialized.CurrentMessage);

        var resolved = host.Services.GetRequiredService<SqlTenantConfiguration>();
        resolved.Name.ShouldBe("DefaultTenants");
        resolved.DataStoreName.ShouldBe("ConfigurationDb");
        resolved.PathName.ShouldBe("tenant");
        resolved.TenantsTableName.ShouldBe("Tenants");
        resolved.TenantFeaturesTableName.ShouldBe("TenantFeatures");
        resolved.TenantRolesTableName.ShouldBe("TenantRoles");
        resolved.UserTenantsTableName.ShouldBe("UserTenants");
    }

    [Fact]
    public void InitializeWithNoRowsFailsNamingSettingsSqlTenantProvider()
    {
        var host = BuildHost(MockGatewayReturning());
        var option = new SqlMultitenancyType();

        var result = option.Initialize(host, null);

        // Why a failed result and not a thrown exception: ServiceTypeBase.RunPhase catches a throwing
        // phase body and returns the failure instead. Its reasoning is that ending the process is the
        // application's call, not the framework's — the host may want to abort on a failed domain or
        // run without it, and it can only choose if the failure arrives as a value. The guarantee this
        // test exists for is unchanged: an empty settings.SqlTenantProviderConfiguration does not boot silently, and
        // the reason names the table to look in.
        result.IsSuccess.ShouldBeFalse();
        result.CurrentMessage!.ToString().ShouldContain("settings.SqlTenantProviderConfiguration");
    }

    // Why: Register never registers IConfiguration at all — if resolving
    // SqlTenantConfiguration still touched the old IConfiguration:"TenantProviders" read, this
    // container would either throw resolving a missing IConfiguration dependency or silently see an
    // unbound section. Resolving succeeds purely off the gateway-backed provider, proving the read
    // path no longer goes through IConfiguration.
    [Fact]
    public void ResolvingSqlTenantConfigurationDoesNotRequireIConfiguration()
    {
        var row = new SqlTenantConfiguration
        {
            Name = "DefaultTenants",
            DataStoreName = "ConfigurationDb",
            PathName = "tenant"
        };
        var host = BuildHost(MockGatewayReturning(row));

        // Why the assertion changed: this used to prove independence from IConfiguration by asserting
        // the container had none. Register now takes IHostApplicationBuilder, which always carries a
        // Configuration, so absence is no longer expressible. The real invariant is that the value
        // comes from the gateway — asserted by resolving it while configuration holds no tenant section.
        Should.NotThrow(() => host.Services.GetRequiredService<SqlTenantConfiguration>());
        host.Services.GetRequiredService<SqlTenantConfiguration>().Name.ShouldBe("DefaultTenants");
        host.Services.GetRequiredService<IConfiguration>().GetSection("tenant").Exists().ShouldBeFalse();
    }

    [Fact]
    public void TheOrganizationsAreReadThroughTheOneProviderOfTheDomain()
    {
        var host = BuildHost(MockGatewayReturning());

        var provider = host.Services.GetRequiredService<OrganizationConfigurationProvider>();

        host.Services.GetRequiredService<IOrganizationConfigurationProvider>().ShouldBeSameAs(provider);
        host.Services.GetRequiredService<IDomainRecordProvider<OrganizationDomainConfiguration>>().ShouldBeSameAs(provider);
    }

    // Why here: the Sql option calls RegisterAlwaysOnContexts, which registers the placement for every multitenancy option (FDW-3692); the API
    // loads this option, the ETL host and the scheduler load SingleTenant, which gets the same registration (tested in Fdw.Services.Tests). The
    // pipeline, data store and calculation registrations all read the placement with ConfigurationPlacementSource.From, which is what this
    // asks of the host the option built.
    [Fact]
    public void EveryHostThatLoadsTheOptionPlacesNewMembersInTheDefaultWorkspace()
    {
        var host = BuildHost(MockGatewayReturning());

        var placement = ConfigurationPlacementSource.From(host.Services);

        placement.ShouldBeOfType<DefaultWorkspacePlacement>();
    }

    // Why the host and not services.BuildServiceProvider(): phase 3 takes the IHost now, and building
    // the container off the same builder keeps the provider the tests resolve from and the one the
    // option initializes against the same object.
    private static IHost BuildHost(IConfigurationGateway gateway)
    {
        var builder = Host.CreateApplicationBuilder();
        var services = builder.Services;
        services.AddSingleton(GatewayProviderFor(gateway));

        // The option reads its settings row under a system elevation, which needs the ambient
        // accessor every real host registers through its authentication domain.
        services.AddSingleton<IAuthenticationContextAccessor, AuthenticationContextAccessor>();

        // The placement reads whether founding makes a default workspace (FDW-4600). Every real host gets that policy from the
        // settings domain, which PlatformServices registers wherever this option loads (Fdw.Services.Data brings the settings
        // package); this host is built from the option alone, so it registers the policy the settings domain would (FDW-4798).
        services.AddSingleton<IWorkspaceFoundingPolicy>(new WorkspaceFoundingPolicy(new Mock<IEffectiveSettingsProvider> { DefaultValueProvider = global::Fdw.Tests.UnstatedSettingsProvider.Instance }.Object));

        var domain = new Mock<IMultitenancyConfigurationProvider>();
        domain.Setup(p => p.Register("Sql", It.IsAny<ISqlTenantProviderImplementationConfigurationProvider>()))
            .Returns(GenericResult.Success());
        domain.Setup(p => p.Get(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(async (string _, CancellationToken ct) =>
            {
                var call = Query.From<SqlTenantConfiguration>("PlatformConfiguration", "settings", "SqlTenantProviderConfiguration").Build();
                var result = await gateway.Execute<IEnumerable<SqlTenantConfiguration>>(call, ct);
                return GenericResult<IMultitenancyImplementationConfiguration>.Success(result.Value?.FirstOrDefault()!);
            });
        services.AddSingleton(domain.Object);
        var option = new SqlMultitenancyType();
        option.Register(builder, loggerFactory: null);
        return builder.Build();
    }

    private static IConfigurationGateway MockGatewayReturning(params SqlTenantConfiguration[] rows)
    {
        var gateway = new Mock<IConfigurationGateway>();
        gateway
            .Setup(g => g.Execute<IEnumerable<SqlTenantConfiguration>>(
                It.IsAny<IDataCommand>(), It.IsAny<DataStoreTarget>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IEnumerable<SqlTenantConfiguration>>.Success(rows));
        return gateway.Object;
    }

    // Why the gateway answers for any connection: these tests exercise what a provider does with
    // its gateway, not which one it selects.
    private static IConfigurationGatewayProvider GatewayProviderFor(IConfigurationGateway gateway)
        => new AnyConnectionGateways(gateway);

    private sealed class AnyConnectionGateways : IConfigurationGatewayProvider
    {
        private readonly IConfigurationGateway _gateway;
        public AnyConnectionGateways(IConfigurationGateway gateway) => _gateway = gateway;
        public int KeyChunkSize => 1000;

        public IGenericResult<IConfigurationGateway> Get(string connectionName)
            => GenericResult<IConfigurationGateway>.Success(_gateway);
        public IGenericResult Register(IConfigurationGateway gateway) => GenericResult.Success();
    }

    // FDW-9172 (h925): a host's container is resolved before the store is there (a composition test, the Endpoints phase mapping its routes), so resolving the singletons the option
    // registers, the organization providers among them, reads nothing: the gateway is strict and answers no call.
    [Fact]
    public void ResolvingTheOptionsSingletonsReadsNothingFromTheStore()
    {
        var gateway = new Mock<IConfigurationGateway>(MockBehavior.Strict);
        var host = BuildHost(gateway.Object);

        host.Services.GetRequiredService<SqlTenantConfigurationSource>().ShouldNotBeNull();
        host.Services.GetRequiredService<IOrganizationImplementationConfigurationProvider>().ShouldNotBeNull();
        host.Services.GetRequiredService<OrganizationConfigurationProvider>().ShouldNotBeNull();
        host.Services.GetRequiredService<IOrganizationConfigurationProvider>().ShouldNotBeNull();
        host.Services.GetRequiredService<ITenantConfigurationProvider>().ShouldNotBeNull();

        gateway.VerifyNoOtherCalls();
    }

    // The place the organization providers read is the row's, asked for after Initialize has read the row once.
    [Fact]
    public void TheOrganizationProvidersTakeTheirPlaceFromTheRowInitializeReads()
    {
        var row = new SqlTenantConfiguration
        {
            Id = Guid.NewGuid(),
            Name = "DefaultTenants",
            DataStoreName = "ConfigurationDb",
            PathName = "tenant",
            TenantsTableName = "Tenants",
            TenantFeaturesTableName = "TenantFeatures",
            TenantRolesTableName = "TenantRoles",
            UserTenantsTableName = "UserTenants"
        };
        var host = BuildHost(MockGatewayReturning(row));
        var initialized = new SqlMultitenancyType().Initialize(host, null);
        initialized.IsSuccess.ShouldBeTrue(initialized.CurrentMessage);

        var domain = host.Services.GetRequiredService<OrganizationConfigurationProvider>();

        domain.DataStoreName.ShouldBe("ConfigurationDb");
        domain.PathName.ShouldBe("tenant");
    }

    // FDW-8314, FDW-8391: the option declares the provider its Initialize makes buildable. The collection asks it after this option's Initialize and only when this
    // option's Register ran, so a host that chose SingleTenant is not asked. The ETL host and the scheduler show that at start (their dev start, 11069 counts).
    [Fact]
    public void TheOptionDeclaresItsOrganizationAndTenantProvidersToBeBuiltAtStartOnceItIsRegistered()
    {
        var option = new SqlMultitenancyType();
        option.AttachedAtStart.ShouldBeEmpty();

        option.Register(Host.CreateApplicationBuilder(), loggerFactory: null).IsSuccess.ShouldBeTrue();

        option.AttachedAtStart.ShouldBe([typeof(OrganizationConfigurationProvider), typeof(TenantConfigurationProvider)], ignoreOrder: true);
    }
}
