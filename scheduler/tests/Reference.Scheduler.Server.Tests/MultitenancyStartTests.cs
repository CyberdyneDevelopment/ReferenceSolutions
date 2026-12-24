using System;
using System.IO;
using System.Linq;
using Fdw.Results;
using Fdw.Services.Abstractions;
using Fdw.Services.Data;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Data.Configuration;
using Fdw.Services.Multitenancy;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;
using Xunit;

namespace Reference.Scheduler.Server.Tests;

/// <summary>
/// The host's Multitenancy domain starts for the option the host's own <c>configurationSchema.json</c> chooses (FDW-8314). On 11-30 the
/// dev ETL host and scheduler refused to start with ABSTRACTIONS3-11066 because an option the host does not choose (Sql) declared a provider the host never
/// registered; no test started anything, so the next round did not see it.
/// </summary>
/// <remarks>
/// What this starts and what it does not: the test calls MultitenancyTypes Configure, Register and Initialize directly (with force: true), not through PlatformServices as the host does, over the host's real schema, with a stand-in for the
/// gateway provider (nothing here reads a database). The other domains, and the host's connection to its configuration database, are not started;
/// a whole-host start needs the configuration store, which the build owner's hosts round and dev deploy provide.
/// </remarks>
// One collection with the schema-load test: both set FDW_CONFIG_SERVER for the length of a load and put it back, and run in parallel otherwise.
[Collection("HostSchemaEnvironment")]
public sealed class MultitenancyStartTests
{
    /// <summary>The domain's phases run to success for the option the schema chooses, with the options it does not choose present in the collection.</summary>
    [Fact]
    public void TheMultitenancyDomainStartsForTheOptionTheHostsSchemaChooses()
    {
        var schema = LoadHostSchema();
        schema.Multitenancy.ShouldBe("SingleTenant", "the host's schema chooses another Multitenancy option than this test starts; start the one it chooses");
        PlatformConnection.Declare(schema.ConnectionRoles.ShouldNotBeNull().Platform.ShouldNotBeNull()).ShouldBeTrue();

        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Services.AddLogging();
        builder.Services.AddSingleton(schema);
        builder.Services.AddSingleton(Mock.Of<IConfigurationGatewayProvider>());

        MultitenancyTypes.Configure(builder, NullLoggerFactory.Instance, force: true).IsSuccess.ShouldBeTrue();
        MultitenancyTypes.Register(builder, NullLoggerFactory.Instance, force: true).IsSuccess.ShouldBeTrue();
        using var host = builder.Build();

        var initialized = MultitenancyTypes.Initialize(host, NullLoggerFactory.Instance, force: true);

        initialized.IsSuccess.ShouldBeTrue(string.Join(" | ", initialized.Messages.Select(message => $"{message.Code}: {message.Message}")));

        // What keeps an option the schema does not choose from being asked at start is that its Register never ran: the collection asks the declarations of the
        // registered options only (FDW-8391). It may declare a provider (the Sql option declares its organization provider); it must not be registered.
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
