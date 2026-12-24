using System.Reflection;
using System.Text.Json;
using Fdw.Data.Abstractions;
using Fdw.Messages;
using Fdw.Results;
using Fdw.Services.Connections;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Connections.MsSql;
using Fdw.Services.Data;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Data.Configuration;
using Fdw.Services.SecretManagers.Abstractions;
using Fdw.Services.Settings;
using FdwReferenceConnections.FileSystem;
using FdwReferenceConnections.FileSystem.Registration;
using FdwReferenceConnections.MsSql;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Moq;
using Shouldly;
using Xunit;

namespace FdwReferenceConnections.Bootstrap.Tests;

/// <summary>
/// A host that declares no secret manager is unchanged by FDW-6360 (release-1.6.0-manager's condition 3 for FDW-6331). Each shipped
/// <c>configurationSchema.json</c> (reference-api 62b689cb, reference-etl f32168f, reference-scheduler 45a29a7, each on feature/FDW-6387 where the containers state TypeId, copied byte for byte except the internal SQL address, published here as "sql.invalid" because this folder is mirrored to GitHub and nothing here connects, into
/// <c>Schemas</c>, and since kept in step with the hosts' FDW-6208 drops of the Description fields whose text moved to the descriptions table: FDW-6589, FDW-6815, FDW-6879, and the data set children, the transform tables, the quality and annotation tables and dg of FDW-6208; and with FDW-6808's data set join column pairs) is loaded the way a host loads it, <see cref="ConfigurationGatewayTypes"/> runs its Register with the real connection kinds registered,
/// and the bootstrap gateways are built as the host builds them.
/// </summary>
/// <remarks>
/// Nothing opens a database. A <see cref="ConfigurationGateway"/> is built without a connection (its constructor and its data store tree read the schema
/// and nothing else), and every assertion here stops there: no command is executed through a gateway and no factory is asked to create a connection, except one
/// strict stand-in whose answer is stated. <see cref="ConfigurationGatewayTypes.SchemaFileName"/> is process-wide, so these tests do not run beside one another.
/// </remarks>
[Collection("ConfigurationGatewayTypes.SchemaFileName")]
[Trait("Category", "Bootstrap")]
public sealed class ShippedSchemasBootstrapTests : IDisposable
{
    // The shipped schemas name their databases through the slot placeholder (FDW-8427: ${databases__devConfigurationDb}, ${databases__devAuthDb}), which the loader takes from the
    // slot file or from an environment variable of that name and refuses to leave unstated. Nothing here opens a database, so each test states the names in the environment, a name
    // no database has, and puts back what was there.
    private static readonly string[] SlotDatabaseVariables = ["databases__devConfigurationDb", "databases__devAuthDb"];

    private readonly string?[] _previousSlotDatabases = [.. SlotDatabaseVariables.Select(variable => Environment.GetEnvironmentVariable(variable))];

    public ShippedSchemasBootstrapTests()
    {
        foreach (var variable in SlotDatabaseVariables)
            Environment.SetEnvironmentVariable(variable, "bootstrap_" + variable);
    }

    public void Dispose()
    {
        for (var index = 0; index < SlotDatabaseVariables.Length; index++)
            Environment.SetEnvironmentVariable(SlotDatabaseVariables[index], _previousSlotDatabases[index]);
    }

    public static TheoryData<string> Hosts => ["reference-api", "reference-etl", "reference-scheduler"];

    // The containers each host's file states across all its stores, counted in the copy's own file (FDW-7275): a number written here is a second copy of the host's file, and it fell behind
    // every time a story added a container (403 for the api when the host had 414). sync-schemas.py makes the copies equal the hosts' files.
    public static TheoryData<string, int> HostsAndTheirContainers => new()
    {
        { "reference-api", ContainersIn("reference-api") },
        { "reference-etl", ContainersIn("reference-etl") },
        { "reference-scheduler", ContainersIn("reference-scheduler") },
    };

    private static string SchemaPath(string host) => Path.Combine(AppContext.BaseDirectory, "Schemas", host + ".configurationSchema.json");

    private static int ContainersIn(string host)
    {
        using var document = JsonDocument.Parse(File.ReadAllBytes(SchemaPath(host)));
        return document.RootElement.GetProperty("ConfigurationSchema").GetProperty("DataStores").EnumerateArray()
            .Sum(store => store.GetProperty("Paths").EnumerateArray().Sum(path => path.GetProperty("Containers").GetArrayLength()));
    }

    private static readonly FieldInfo ConnectionProviderField = typeof(ConfigurationGateway).GetField("_connectionProvider", BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new InvalidOperationException("ConfigurationGateway no longer holds its provider in _connectionProvider; this test reads it there");

    private static readonly FieldInfo FactoryPolicyField = typeof(FileSystemConnectionFactory).GetField("_joinPolicy", BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new InvalidOperationException("FileSystemConnectionFactory no longer holds the join policy in _joinPolicy; this test reads it there");

    private sealed class Booted : IDisposable
    {
        public Booted(string host, CapturingLoggerFactory logs, Action<IHostApplicationBuilder>? after = null)
        {
            Schema = ConfigurationSchemaLoader.Load(SchemaPath(host), logs.CreateLogger("schema"));
            var builder = Host.CreateApplicationBuilder();
            builder.Services.AddLogging();
            // The data store tree is built by a gateway the container hands out, which takes its logger from the container: its failures must reach
            // this capture, or a store that was left out of the tree would pass these tests in silence (FDW-6387).
            builder.Services.AddSingleton<ILoggerFactory>(logs);
            // Why each kind is registered here, forced, before the collection registers (FDW-6270): an option's phases run once per process, and the
            // collection's own force reaches only the collection, not the options it calls. Without this the first host in the process gets every kind's
            // factory and every later one gets none ("connection 'ServerConfiguration' names factory 'IFileSystemConnectionFactory', which is not registered").
            // The collection's Register then skips them, as the pipeline tests' hosts do.
            foreach (var kind in ConnectionTypes.All().Values)
                kind.Register(builder, logs, force: true).IsSuccess.ShouldBeTrue(kind.Name);

            var kinds = ConnectionTypes.Register(builder, logs, force: true);
            kinds.IsSuccess.ShouldBeTrue(kinds.CurrentMessage);
            _previous = ConfigurationGatewayTypes.SchemaFileName;
            ConfigurationGatewayTypes.SchemaFileName = SchemaPath(host);
            Registered = ConfigurationGatewayTypes.Register(builder, logs, force: true);
            // What a host registers once its configuration gateway is open.
            after?.Invoke(builder);
            Services = builder.Services.BuildServiceProvider();
        }

        private readonly string _previous;

        public IGenericResult<Microsoft.Extensions.Hosting.IHostApplicationBuilder> Registered { get; }

        public IGenericResult<ConfigurationSchema> Schema { get; }

        public ServiceProvider Services { get; }

        public void Dispose()
        {
            ConfigurationGatewayTypes.SchemaFileName = _previous;
            Services.Dispose();
        }
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    [Trait("Priority", "P0")]
    public void TheShippedSchemaDeclaresNoSecretManagerAndRegisterSucceedsWithNoCodedRefusal(string host)
    {
        var logs = new CapturingLoggerFactory();
        using var booted = new Booted(host, logs);

        booted.Schema.IsSuccess.ShouldBeTrue(booted.Schema.CurrentMessage);
        booted.Schema.Value!.SecretManagers.ShouldBeEmpty();
        booted.Registered.IsSuccess.ShouldBeTrue(booted.Registered.CurrentMessage);
        logs.Errors.ShouldBeEmpty();
        // The schema-backed provider is kept out of the container, so no host can reach it by asking for it.
        booted.Services.GetService<SchemaSecretManagerProvider>().ShouldBeNull();
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    [Trait("Priority", "P0")]
    public async Task EveryBootstrapConnectionIsBuiltThroughItsKindsOwnProviderAndTheSecretManagersItIsGivenAreEmpty(string host)
    {
        var logs = new CapturingLoggerFactory();
        using var booted = new Booted(host, logs);
        booted.Registered.IsSuccess.ShouldBeTrue(booted.Registered.CurrentMessage);
        var gateways = booted.Services.GetRequiredService<IConfigurationGatewayProvider>();
        var declared = booted.Schema.Value!.Connections.Select(connection => (connection.Name, connection.Implementation)).ToList();
        declared.Select(connection => connection.Name).Order().ShouldBe(["AuthDb", "PlatformConfiguration", "ServerConfiguration"]);

        foreach (var (name, implementation) in declared)
        {
            var gateway = gateways.Get(name);

            gateway.IsSuccess.ShouldBeTrue($"{name}: {gateway.CurrentMessage}");
            var provider = ConnectionProviderField.GetValue(gateway.Value).ShouldNotBeNull();
            provider.GetType().ShouldBe(implementation switch
            {
                "MsSql" => typeof(MsSqlConnectionProvider),
                "FileSystem" => typeof(FileSystemConnectionProvider),
                _ => throw new InvalidOperationException($"{name} is declared as '{implementation}', a kind this test does not know"),
            });
            if (provider is MsSqlConnectionProvider)
            {
                var secrets = provider.GetType().GetField("_secretManagerProvider", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(provider)
                    .ShouldBeOfType<SchemaSecretManagerProvider>();
                (await secrets.Get(TestContext.Current.CancellationToken)).Value.ShouldBeEmpty();
                (await secrets.Get("anything", TestContext.Current.CancellationToken)).IsFailure.ShouldBeTrue();
            }
        }

        logs.Errors.ShouldBeEmpty();
    }

    [Theory]
    [MemberData(nameof(HostsAndTheirContainers))]
    [Trait("Priority", "P0")]
    public void EveryStoreTheShippedSchemaDeclaresIsBuiltWithTheContainersItsFileStatesAndNoStoreFailureIsLogged(string host, int containersTheFileStates)
    {
        var logs = new CapturingLoggerFactory();
        using var booted = new Booted(host, logs);
        booted.Registered.IsSuccess.ShouldBeTrue(booted.Registered.CurrentMessage);
        var declared = booted.Schema.Value!.DataStores;
        declared.Sum(store => store.Paths.Sum(path => path.Containers.Count)).ShouldBe(containersTheFileStates);
        var gateway = booted.Services.GetRequiredService<IConfigurationGatewayProvider>().Get("PlatformConfiguration");
        gateway.IsSuccess.ShouldBeTrue(gateway.CurrentMessage);

        // Reading DataStores builds the whole tree, once. A store whose build failed is left out of it with only a log (ConfigurationGateway.BuildStore),
        // so presence, and the count of containers each store holds, is what shows that every container was accepted by its store's builder.
        var built = gateway.Value!.DataStores;

        built.Select(store => store.Name).Order().ShouldBe(declared.Select(store => store.Name).Order());
        foreach (var store in declared)
        {
            var builtStore = built.Single(candidate => string.Equals(candidate.Name, store.Name, StringComparison.OrdinalIgnoreCase));
            builtStore.Paths.Sum(path => path.Containers.Count).ShouldBe(store.Paths.Sum(path => path.Containers.Count), store.Name);
        }

        logs.Errors.ShouldBeEmpty();
    }

    // FDW-8773: a table whose parent a host declares is declared too. FDW-8724 added pipe.PipelineIntendedFlow to the database and not to the hosts' files, so a host
    // found no foreign key from it to GraphPipelineConfiguration (NoForeignKeyToParent, DATA-61015) and every read of the parent answered 500 (GET /datasets, GET /lineage/groups).
    // The tree each real schema builds holds the container, and the parent holds the key that owns it.
    [Theory]
    [MemberData(nameof(Hosts))]
    [Trait("Priority", "P0")]
    public void ThePipelineTheShippedSchemaDeclaresOwnsItsIntendedFlowsThroughAForeignKeyTheParentFinds(string host)
    {
        var logs = new CapturingLoggerFactory();
        using var booted = new Booted(host, logs);
        booted.Registered.IsSuccess.ShouldBeTrue(booted.Registered.CurrentMessage);
        var gateway = booted.Services.GetRequiredService<IConfigurationGatewayProvider>().Get("PlatformConfiguration");
        gateway.IsSuccess.ShouldBeTrue(gateway.CurrentMessage);

        var pipe = gateway.Value!.DataStores.Single(store => string.Equals(store.Name, "PlatformConfiguration", StringComparison.Ordinal)).Path("pipe");
        pipe.IsSuccess.ShouldBeTrue(pipe.CurrentMessage);
        var flows = pipe.Value!.Container("PipelineIntendedFlow");
        flows.IsSuccess.ShouldBeTrue($"{host}: {flows.CurrentMessage}");
        var parent = pipe.Value.Container("GraphPipelineConfiguration");
        parent.IsSuccess.ShouldBeTrue(parent.CurrentMessage);

        var referencing = parent.Value!.ReferencingKeys;
        referencing.IsSuccess.ShouldBeTrue(referencing.CurrentMessage);
        referencing.Value!.Count(binding => string.Equals(binding.Owner.Name, "PipelineIntendedFlow", StringComparison.Ordinal) && binding.Key.KeyFields.Count > 0)
            .ShouldBe(1, $"{host}: GraphPipelineConfiguration finds one key from PipelineIntendedFlow");
        logs.Errors.ShouldBeEmpty();
    }

    // FDW-8773: a data store that is abstract has no connection (FDW-8723), and the schema is what a save writes by: a ConnectionId the schema declares NOT NULL refuses it. The
    // database column was made nullable and the hosts' files were not.
    [Theory]
    [MemberData(nameof(Hosts))]
    [Trait("Priority", "P0")]
    public void TheShippedSchemaDeclaresTheConnectionOfADataStoreNullableSoAnAbstractStoreCanBeSaved(string host)
    {
        var logs = new CapturingLoggerFactory();
        using var booted = new Booted(host, logs);
        booted.Registered.IsSuccess.ShouldBeTrue(booted.Registered.CurrentMessage);
        var gateway = booted.Services.GetRequiredService<IConfigurationGatewayProvider>().Get("PlatformConfiguration");
        gateway.IsSuccess.ShouldBeTrue(gateway.CurrentMessage);

        var container = gateway.Value!.DataStores.Single(store => string.Equals(store.Name, "PlatformConfiguration", StringComparison.Ordinal)).Path("data").Value!.Container("DataStore");
        container.IsSuccess.ShouldBeTrue(container.CurrentMessage);

        container.Value!.Schema.Fields.Single(field => string.Equals(field.Name, "ConnectionId", StringComparison.Ordinal)).IsNullable.ShouldBeTrue(host);
        logs.Errors.ShouldBeEmpty();
    }

    // FDW-8053: the file connection factory takes the join policy, which reads the server settings through the configuration gateways, one of whose
    // connections that factory makes. A cycle there parks a host with no exception and no log line, so the build is held to a time.
    [Theory]
    [MemberData(nameof(Hosts))]
    [Trait("Priority", "P0")]
    public async Task TheFileConnectionFactoryTheJoinPolicyAndTheServerSettingsAreBuiltFromTheHostsRegistrations(string host)
    {
        var logs = new CapturingLoggerFactory();
        using var booted = new Booted(host, logs, builder => RegisterSettings(builder, logs));
        booted.Registered.IsSuccess.ShouldBeTrue(booted.Registered.CurrentMessage);

        var built = await Task.Run(
                () => (
                    Factory: booted.Services.GetRequiredService<IFileSystemConnectionFactory>(),
                    Policy: booted.Services.GetRequiredService<IInMemoryJoinPolicy>(),
                    Settings: booted.Services.GetRequiredService<IServerSettingConfigurationProvider>(),
                    Server: booted.Services.GetRequiredService<IConfigurationGatewayProvider>().Get("ServerConfiguration")),
                TestContext.Current.CancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);

        built.Policy.ShouldBeOfType<InMemoryJoinPolicy>();
        built.Settings.ShouldNotBeNull();
        built.Server.IsSuccess.ShouldBeTrue(built.Server.CurrentMessage);
        FactoryPolicyField.GetValue(built.Factory).ShouldBeSameAs(built.Policy);
        logs.Errors.ShouldBeEmpty();
    }

    // The Settings domain as a host registers it. Why each option is forced first: the same reason as the connection kinds above.
    private static void RegisterSettings(IHostApplicationBuilder builder, ILoggerFactory logs)
    {
        foreach (var option in SettingsServiceTypes.All().Values)
            option.Register(builder, logs, force: true).IsSuccess.ShouldBeTrue(option.Name);

        var registered = SettingsServiceTypes.Register(builder, logs, force: true);
        registered.IsSuccess.ShouldBeTrue(registered.CurrentMessage);
    }

    [Fact]
    [Trait("Priority", "P0")]
    public void TheBareFactoryWrapperIsGoneSoThereIsOnePath()
        => typeof(ConfigurationGateway).Assembly.GetType("Fdw.Services.Data.ConfigurationConnectionProvider").ShouldBeNull();

    [Theory]
    [MemberData(nameof(Hosts))]
    [Trait("Priority", "P0")]
    public async Task AWindowsAuthConnectionThatStatesNoAdditionalPropertiesPassesTheMovedNullCheck(string host)
    {
        var schema = ConfigurationSchemaLoader.Load(SchemaPath(host), new CapturingLoggerFactory().CreateLogger("schema")).Value!;
        var platform = schema.Connections.OfType<MsSqlConnectionConfiguration>().Single(connection => connection.Name == "PlatformConfiguration");
        platform.AuthenticationType.ShouldBe("WindowsAuth");
        platform.AdditionalProperties = null!;
        // The factory is a strict stand-in that states its one answer: it is asked to create the connection with no secret, and builds nothing.
        var factory = new Mock<IMsSqlConnectionFactory>(MockBehavior.Strict);
        var connection = new Mock<IGenericConnection>(MockBehavior.Strict).Object;
        factory.Setup(f => f.Create(platform, (string?)null)).Returns(GenericResult<IGenericConnection>.Success(connection));
        var provider = ConnectionTypes.ByName("MsSql").ImplementationProvider(factory.Object, new SchemaSecretManagerProvider(new Dictionary<string, ISecretManager>()), null);
        provider.IsSuccess.ShouldBeTrue(provider.CurrentMessage);

        var created = await provider.Value!.Create(platform, TestContext.Current.CancellationToken);

        created.IsSuccess.ShouldBeTrue(created.CurrentMessage);
        factory.Verify(f => f.Create(platform, (string?)null), Times.Once);
    }

    private sealed class CapturingLoggerFactory : ILoggerFactory
    {
        public List<string> Errors { get; } = [];

        public void AddProvider(ILoggerProvider provider)
        {
        }

        public ILogger CreateLogger(string categoryName) => new Capturing(Errors);

        public void Dispose()
        {
        }

        private sealed class Capturing(List<string> errors) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                if (logLevel >= LogLevel.Error)
                    errors.Add(formatter(state, exception));
            }
        }
    }
}
