using System.Text.Json.Nodes;
using Fdw.Data.Abstractions;
using Fdw.Services.Abstractions;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Data;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Data.Configuration;
using Fdw.Services.Descriptions;
using Fdw.Services.Settings;
using FdwReferenceConnections.FileSystem.Registration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.FileSystem.Tests.Integration;

/// <summary>
/// FDW-8053: where the settings are kept in files, the join setting is read through a file connection that holds the join policy, and that read
/// asks the policy nothing, so it never reads the setting inside its own read.
/// </summary>
[Collection("FileSystemRecordFormats")]
public sealed class FileSystemSettingStoreJoinPolicyTests
{
    private const string Store = "PlatformConfiguration";
    private const string Audit = "2026-01-01T00:00:00+00:00";

    [Theory]
    [Trait("Category", "DataSets.FDW8053")]
    [InlineData("false", false)]
    [InlineData("true", true)]
    public async Task TheSettingKeptInFilesIsReadAndItsReadAsksTheJoinPolicyNothing(string stated, bool expected)
    {
        var root = Directory.CreateTempSubdirectory("fdw-fs-joinsetting-").FullName;
        try
        {
            WriteSetting(root, stated);
            var held = new Mock<IInMemoryJoinPolicy>(MockBehavior.Strict);
            using var provider = Services(root, held.Object).BuildServiceProvider();
            var policy = new InMemoryJoinPolicy(Settings(provider.GetRequiredService<IConfigurationGatewayProvider>()), NullLogger<InMemoryJoinPolicy>.Instance);
            // What the file connection is given: the policy over these files, counted.
            held.Setup(p => p.IgnoresCase(It.IsAny<CancellationToken>())).Returns((CancellationToken token) => policy.IgnoresCase(token));

            var answer = await held.Object.IgnoresCase(TestContext.Current.CancellationToken);

            answer.IsSuccess.ShouldBeTrue(answer.CurrentMessage);
            answer.Value.ShouldBe(expected);
            // The one ask is this test's own.
            held.Verify(p => p.IgnoresCase(It.IsAny<CancellationToken>()), Times.Once);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    // A gateway over the settings store, whose file connection the factory makes with this join policy.
    private static ServiceCollection Services(string root, IInMemoryJoinPolicy policy)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(policy);
        services.AddSingleton<IFileSystemConnectionFactory, FileSystemConnectionFactory>();
        services.AddSingleton<IImplementationServiceProvider<IGenericConnection, IConnectionImplementationConfiguration>>(
            sp => new FileSystemConnectionProvider(sp.GetRequiredService<IFileSystemConnectionFactory>()));
        services.AddSingleton(ConfigurationSchemaLoader.Load(SchemaPointingAt(root)));
        services.AddSingleton<IConfigurationGatewayProvider>(sp =>
        {
            var gateways = new ConfigurationGatewayProvider();
            gateways.Register(new ConfigurationGateway(
                Store,
                sp.GetRequiredService<IImplementationServiceProvider<IGenericConnection, IConnectionImplementationConfiguration>>(),
                sp.GetRequiredService<ConfigurationSchema>(),
                sp.GetService<ILogger<ConfigurationGateway>>()));
            return gateways;
        });
        return services;
    }

    private static ServerSettingConfigurationProvider Settings(IConfigurationGatewayProvider gateways)
    {
        var settings = new ServerSettingConfigurationProvider(
            NullLogger<ServerSettingConfigurationProvider>.Instance, gateways, Store, "settings", "ServerSetting",
            new Lazy<IDescriptionWriter>(() => new Mock<IDescriptionWriter>(MockBehavior.Strict).Object),
            new Lazy<IDescriptionQueries>(() => new Mock<IDescriptionQueries>(MockBehavior.Strict).Object));
        settings.Register("ServerSetting", new ServerSettingImplementationConfigurationProvider(
            NullLogger<ServerSettingImplementationConfigurationProvider>.Instance, gateways, Store, "settings", "ServerSettingConfiguration"));
        return settings;
    }

    private static string SchemaPointingAt(string root)
    {
        var node = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "settingStoreSchema.json")))!;
        node["ConfigurationSchema"]!["Connections"]!.AsArray()[0]!["Configuration"]!["Root"] = root;
        var target = Path.Combine(root, "settingStoreSchema.json");
        File.WriteAllText(target, node.ToJsonString());
        return target;
    }

    // The join setting's domain record and its value row, as a file settings store holds them.
    private static void WriteSetting(string root, string value)
    {
        var folder = Directory.CreateDirectory(Path.Combine(root, "settings")).FullName;
        File.WriteAllText(Path.Combine(folder, "ServerSetting.json"), new JsonArray(Row(
            ("Id", "019f8a10-8053-7000-a000-000000000001"),
            ("Name", SettingDefinitions.InMemoryJoinIgnoresCase),
            ("Domain", "ServerSetting"),
            ("Implementation", "ServerSetting"))).ToJsonString());
        File.WriteAllText(Path.Combine(folder, "ServerSettingConfiguration.json"), new JsonArray(Row(
            ("ServerSettingRowId", 1),
            ("SettingValue", value),
            ("DataType", "Boolean"),
            ("IsActive", true),
            ("IsLocked", false))).ToJsonString());
    }

    // One current row: its own columns, and those every versioned row carries.
    private static JsonObject Row(params (string Column, JsonNode? Value)[] own)
    {
        var row = new JsonObject
        {
            ["RowId"] = 1,
            ["TenantId"] = Guid.Empty.ToString(),
            ["IsCurrent"] = true,
            ["IsDeleted"] = false,
            ["CreateDate"] = Audit,
            ["CreateBy"] = "test",
            ["CreateOnBehalfOf"] = "test",
            ["ModifyDate"] = Audit,
            ["ModifyBy"] = "test",
            ["ModifyOnBehalfOf"] = "test",
        };
        foreach (var (column, value) in own)
        {
            row[column] = value;
        }

        return row;
    }
}
