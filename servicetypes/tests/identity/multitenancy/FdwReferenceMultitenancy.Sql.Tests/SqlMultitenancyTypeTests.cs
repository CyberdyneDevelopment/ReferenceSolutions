using Fdw.Services.Organizations;
using Fdw.Services.Organizations.Configuration;
using Fdw.Services.Tenants;
using Microsoft.Extensions.Hosting;
using Fdw.Commands.Data;
using Fdw.Commands.Data.Abstractions;
using Fdw.Results;
using Fdw.Services.Data.Abstractions;
using FdwReferenceMultitenancy.Sql.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Fdw.Services.Multitenancy;
using FdwReferenceMultitenancy.Sql.Registration;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Configuration;
using Fdw.Services.Workspaces;
using Fdw.Services.Multitenancy.Abstractions;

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

        // Asserted as a result, not only as "does not throw": a refused phase is a failed result.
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
        TenantTypes.Register(builder, NullLoggerFactory.Instance, force: true).IsSuccess.ShouldBeTrue();
        OrganizationTypes.Register(builder, NullLoggerFactory.Instance, force: true).IsSuccess.ShouldBeTrue();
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

    // FDW-8314, FDW-8391: TenantTypes and OrganizationTypes declare the providers that are built at start; the option states only where the rows are.
    [Fact]
    public void TheOptionStatesWhereTheTenantsAndOrganizationsAreStored()
    {
        var builder = Host.CreateApplicationBuilder();
        var option = new SqlMultitenancyType();

        option.Register(builder, loggerFactory: null).IsSuccess.ShouldBeTrue();

        option.AttachedAtStart.ShouldBeEmpty();
        builder.Services.ShouldContain(service => service.ServiceType == typeof(TenantStore));
        builder.Services.ShouldContain(service => service.ServiceType == typeof(OrganizationStore));
    }
}
