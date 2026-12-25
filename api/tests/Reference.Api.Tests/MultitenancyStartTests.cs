using System;
using System.IO;
using System.Linq;
using System.Threading;
using Fdw.Results;
using Fdw.Services.Abstractions;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Data;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Data.Configuration;
using Fdw.Services.Multitenancy;
using Fdw.Services.Multitenancy.Abstractions;
using Fdw.Services.Organizations;
using Fdw.Services.Tenants;
using FdwReferenceMultitenancy.Sql;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;
using Xunit;

namespace Reference.Api.Tests;

/// <summary>
/// The host's Multitenancy domain starts for the option the host's own <c>configurationSchema.json</c> chooses (FDW-8314). On 11-30 the dev API
/// refused to start with ABSTRACTIONS3-11067 (SERVICES-61006, 61002): the start check built the organization provider before the Sql option had attached
/// its implementation to the tenant domain, and the provider's factory reads the tenant row through that domain. No test started anything, so the next
/// round did not see it.
/// </summary>
/// <remarks>
/// What this starts and what it does not: the test calls MultitenancyTypes Configure, Register and Initialize directly (with force: true), not through PlatformServices as the host does, over the host's real schema. The tenant domain is a
/// stand-in that serves the one settings row (nothing here reads a database). The other domains, and the host's connection to its configuration
/// database, are not started; a whole-host start needs the configuration store, which the build owner's hosts round and dev deploy provide.
/// </remarks>
// One collection with the schema-load test: both set FDW_CONFIG_SERVER for the length of a load and put it back, and run in parallel otherwise.
[Collection("HostSchemaEnvironment")]
public sealed class MultitenancyStartTests
{
    /// <summary>
    /// The domain's phases run to success for the Sql option, whose organization provider needs the row its own Initialize reads, and only the option the
    /// schema chooses is registered.
    /// </summary>
    [Fact]
    public void TheMultitenancyDomainStartsForTheOptionTheHostsSchemaChooses()
    {
        var schema = LoadHostSchema();
        schema.Multitenancy.ShouldBe("Sql", "the host's schema chooses another Multitenancy option than this test starts; start the one it chooses");
        PlatformConnection.Declare(schema.ConnectionRoles.ShouldNotBeNull().Platform.ShouldNotBeNull()).ShouldBeTrue();

        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Services.AddLogging();
        builder.Services.AddSingleton(schema);
        builder.Services.AddSingleton(Mock.Of<IConfigurationGatewayProvider>());

        // What the option's Initialize requires of its host: the ambient accessor its tenant read elevates through. Every real host gets it from its authentication domain.
        builder.Services.AddSingleton<IAuthenticationContextAccessor, AuthenticationContextAccessor>();

        MultitenancyTypes.Configure(builder, NullLoggerFactory.Instance, force: true).IsSuccess.ShouldBeTrue();
        MultitenancyTypes.Register(builder, NullLoggerFactory.Instance, force: true).IsSuccess.ShouldBeTrue();
        TenantTypes.Register(builder, NullLoggerFactory.Instance, force: true).IsSuccess.ShouldBeTrue();
        OrganizationTypes.Register(builder, NullLoggerFactory.Instance, force: true).IsSuccess.ShouldBeTrue();

        // The tenant domain is the one stand-in: it takes the Sql implementation and serves the tenant row, as the domain does once the host's
        // configuration store answers. The domain Register registered is replaced by it.
        var row = new SqlTenantConfiguration
        {
            Id = Guid.NewGuid(),
            Name = "DefaultTenants",
            DataStoreName = schema.ConnectionRoles.Platform,
            PathName = "tenant",
            TenantsTableName = "Tenants",
            TenantFeaturesTableName = "TenantFeatures",
            TenantRolesTableName = "TenantRoles",
            UserTenantsTableName = "UserTenants"
        };
        var domain = new Mock<IMultitenancyConfigurationProvider>();
        domain.Setup(p => p.Register("Sql", It.IsAny<ISqlTenantProviderImplementationConfigurationProvider>())).Returns(GenericResult.Success());
        domain.Setup(p => p.Get(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IMultitenancyImplementationConfiguration>.Success(row));
        domain.As<IDomainConfigurationProvider>().Setup(p => p.AttachedImplementations()).Returns(GenericResult.Success());
        builder.Services.RemoveAll<IMultitenancyConfigurationProvider>();
        builder.Services.AddSingleton(domain.Object);
        using var host = builder.Build();

        var initialized = MultitenancyTypes.Initialize(host, NullLoggerFactory.Instance, force: true);

        initialized.IsSuccess.ShouldBeTrue(string.Join(" | ", initialized.Messages.Select(message => $"{message.Code}: {message.Message}")));

        // The tenant and organization providers take their place from the row the option has read, so they start after it.
        var tenants = TenantTypes.Initialize(host, NullLoggerFactory.Instance, force: true);
        tenants.IsSuccess.ShouldBeTrue(string.Join(" | ", tenants.Messages.Select(message => $"{message.Code}: {message.Message}")));
        var organizations = OrganizationTypes.Initialize(host, NullLoggerFactory.Instance, force: true);
        organizations.IsSuccess.ShouldBeTrue(string.Join(" | ", organizations.Messages.Select(message => $"{message.Code}: {message.Message}")));

        // What keeps an option the schema does not choose from being asked at start is that its Register never ran: the collection asks the declarations of the
        // registered options only (FDW-8391).
        var options = MultitenancyTypes.All().Select(entry => entry.Value).ToList();
        options.Count(option => !string.Equals(option.Name, schema.Multitenancy, StringComparison.OrdinalIgnoreCase)).ShouldBeGreaterThan(0, "the host references no other Multitenancy option, so this guard proves nothing");
        foreach (var option in options)
        {
            (option as IAttachesAtStart).ShouldNotBeNull().Registered.ShouldBe(
                string.Equals(option.Name, schema.Multitenancy, StringComparison.OrdinalIgnoreCase),
                $"the option '{option.Name}' must be registered only when it is the one this host chooses ('{schema.Multitenancy}')");
        }
    }

    // The schema the host ships, loaded as the existing schema test loads it (the leak-guard placeholder needs a value for the duration of the load).
    private static ConfigurationSchema LoadHostSchema()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "configurationSchema.json");
        File.Exists(path).ShouldBeTrue($"the host ships no configurationSchema.json at '{path}'");

        // The live copy's slot file and the tier placeholder, for the length of the load (see SlotFileScope).
        using var scope = SlotFileScope.OnSlotA();

        var loaded = ConfigurationSchemaLoader.Load(path, NullLogger.Instance);
        loaded.IsSuccess.ShouldBeTrue(string.Join(" | ", loaded.Messages.Select(message => $"{message.Code}: {message.Message}")));
        return loaded.Value.ShouldNotBeNull();
    }
}
