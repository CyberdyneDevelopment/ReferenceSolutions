using System.Text.Json;
using Fdw.Services.Data.Abstractions;
using Shouldly;
using Xunit;

namespace FdwReferenceConnections.Bootstrap.Tests;

/// <summary>
/// Each of the SampleApi template's four <c>ConnectionType</c> choices scaffolds a <c>configurationSchema.json</c> whose data stores a host can build
/// (FDW-6387, FDW-6429). Nothing is scaffolded: the template's own <c>//#if</c> blocks are evaluated here for each choice, and the file that would
/// be written is read.
/// </summary>
/// <remarks>
/// A connection type with a data store type (MsSql, FileSystem) declares the platform store over itself, and each of its containers states that
/// connection type's own container type option. A connection type with none (PostgreSql, Sqlite) is still offered as a connection but declares no
/// platform store, because a store over it is left out of the tree and a host that needs it cannot start.
/// </remarks>
[Trait("Category", "Bootstrap")]
public sealed class SampleApiTemplateSchemaTests
{
    private static readonly string[] Offered = ["MsSql", "PostgreSql", "Sqlite", "FileSystem"];

    public static TheoryData<string> Choices => [.. Offered];

    // The container type options a connection type's own data store accepts.
    private static readonly Dictionary<string, string[]> OwnContainerTypes = new(StringComparer.Ordinal)
    {
        ["MsSql"] = ["Table", "View"],
        ["FileSystem"] = ["File"],
    };

    [Theory]
    [MemberData(nameof(Choices))]
    [Trait("Priority", "P0")]
    public void EachChoiceDeclaresAPlatformStoreOnlyOverAConnectionTypeThatHasADataStoreTypeAndItsContainersStateThatTypesOwnOption(string connectionType)
    {
        using var scaffolded = JsonDocument.Parse(Scaffold(connectionType));
        var schema = scaffolded.RootElement.GetProperty("ConfigurationSchema");

        // The choice is still offered as a connection, whatever has a data store type.
        schema.GetProperty("Connections").EnumerateArray()
            .Single(connection => connection.GetProperty("Name").GetString() == "PlatformConfiguration")
            .GetProperty("Implementation").GetString().ShouldBe(connectionType);

        var stores = schema.GetProperty("DataStores").EnumerateArray().ToList();
        stores.Select(store => store.GetProperty("Name").GetString()).First().ShouldBe("ServerConfiguration");
        var platform = stores.SingleOrDefault(store => store.GetProperty("Name").GetString() == "PlatformConfiguration");

        if (!OwnContainerTypes.TryGetValue(connectionType, out var own))
        {
            // No data store type for this connection type: no store is declared over it.
            platform.ValueKind.ShouldBe(JsonValueKind.Undefined, $"{connectionType} has no data store type, so the template declares no store over it");
            stores.Count.ShouldBe(1);
            return;
        }

        platform.ValueKind.ShouldBe(JsonValueKind.Object, $"{connectionType} has a data store type, so the template declares the platform store over it");
        var implementation = platform.GetProperty("Implementation").GetString().ShouldNotBeNull();
        implementation.ShouldBe(connectionType);
        DataStoreTypes.All().Select(type => type.Name).ShouldContain(implementation, $"{implementation} must be a registered data store type");

        var containers = platform.GetProperty("Paths").EnumerateArray().SelectMany(path => path.GetProperty("Containers").EnumerateArray()).ToList();
        containers.ShouldNotBeEmpty();
        foreach (var container in containers)
        {
            var name = container.GetProperty("Name").GetString();
            container.TryGetProperty("TypeId", out var typeId).ShouldBeTrue($"{name} states no TypeId under {connectionType}");
            own.ShouldContain(typeId.GetString().ShouldNotBeNull(), $"{name} under {connectionType}");
            container.TryGetProperty("ContainerType", out _).ShouldBeFalse($"{name} states ContainerType, a key nothing binds");
        }
    }

    // The template's //#if blocks for one ConnectionType, then the placeholders a file cannot be parsed with, so the result is the file a person would get.
    private static string Scaffold(string connectionType)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Template", "configurationSchema.json");
        var kept = new List<string>();
        var open = new Stack<bool>();
        foreach (var line in File.ReadAllLines(path))
        {
            var trimmed = line.TrimStart();
            if (trimmed.StartsWith("//#if", StringComparison.Ordinal))
            {
                open.Push(Holds(trimmed["//#if".Length..].Trim().Trim('(', ')').Trim(), connectionType));
            }
            else if (trimmed.StartsWith("//#endif", StringComparison.Ordinal))
            {
                open.Pop();
            }
            else if (open.All(holds => holds))
            {
                kept.Add(line);
            }
        }

        open.ShouldBeEmpty("every //#if in the template is closed");
        return string.Join('\n', kept)
            .Replace("CONNECTION_TYPE", connectionType, StringComparison.Ordinal)
            .Replace("DB_PORT", "1433", StringComparison.Ordinal);
    }

    // The conditions the template uses: IsServerBacked, ConnectionType == "X", and || between them.
    private static bool Holds(string condition, string connectionType)
        => condition.Split("||").Select(term => term.Trim()).Any(term => term switch
        {
            "IsServerBacked" => connectionType is "MsSql" or "PostgreSql",
            "IsFileBacked" => connectionType is "Sqlite" or "FileSystem",
            _ when term.StartsWith("ConnectionType ==", StringComparison.Ordinal) => term["ConnectionType ==".Length..].Trim().Trim('"') == connectionType,
            _ => throw new InvalidOperationException($"The template uses a condition this test does not evaluate: '{term}'"),
        });
}
