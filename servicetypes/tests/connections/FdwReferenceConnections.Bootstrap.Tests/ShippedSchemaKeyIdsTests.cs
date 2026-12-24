using System.Text.Json;
using FdwReferenceConfigurationSchema.Tools;
using Shouldly;
using Xunit;

namespace FdwReferenceConnections.Bootstrap.Tests;

/// <summary>
/// A foreign key in a shipped <c>configurationSchema.json</c> holds the id of the key it references and no table name (FDW-9984, FDW-10010).
/// Every key states its id, the one <see cref="SchemaKey.IdOf"/> gives for its path, container and name; a foreign key cites the id of a key the same store holds;
/// and the two name members are gone.
/// </summary>
[Trait("Category", "Bootstrap")]
public sealed class ShippedSchemaKeyIdsTests
{
    public static TheoryData<string> Hosts => ["reference-api", "reference-etl", "reference-scheduler"];

    private static IEnumerable<JsonElement> Stores(JsonDocument document) =>
        document.RootElement.GetProperty("ConfigurationSchema").GetProperty("DataStores").EnumerateArray();

    private static JsonDocument Open(string host) =>
        JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Schemas", host + ".configurationSchema.json")));

    private static IEnumerable<(string Path, string Container, JsonElement Key)> Keys(JsonElement store) =>
        from path in store.GetProperty("Paths").EnumerateArray()
        from container in path.GetProperty("Containers").EnumerateArray()
        from key in container.GetProperty("Keys").EnumerateArray()
        select (path.GetProperty("Name").GetString()!, container.GetProperty("Name").GetString()!, key);

    private static string Label(JsonElement store, (string Path, string Container, JsonElement Key) entry) =>
        $"{store.GetProperty("Name").GetString()}.{entry.Path}.{entry.Container}.{entry.Key.GetProperty("Name").GetString()}";

    [Theory]
    [MemberData(nameof(Hosts))]
    public void Every_key_states_the_id_its_path_container_and_name_give(string host)
    {
        using var document = Open(host);

        var wrong = Stores(document)
            .SelectMany(store => Keys(store)
                .Where(entry => entry.Key.GetProperty("Id").GetGuid() != SchemaKey.IdOf(entry.Path, entry.Container, entry.Key.GetProperty("Name").GetString()!))
                .Select(entry => Label(store, entry)))
            .ToList();

        wrong.ShouldBeEmpty();
    }

    [Theory]
    [MemberData(nameof(Hosts))]
    public void Every_foreign_key_cites_the_id_of_a_key_its_store_holds_and_names_no_table(string host)
    {
        using var document = Open(host);

        var problems = new List<string>();
        foreach (var store in Stores(document))
        {
            var held = Keys(store).Select(entry => entry.Key.GetProperty("Id").GetGuid()).ToHashSet();
            foreach (var entry in Keys(store))
            {
                if (entry.Key.TryGetProperty("ReferencedContainerName", out _) || entry.Key.TryGetProperty("ReferencedKeyName", out _))
                    problems.Add(Label(store, entry) + " names a table or key");

                if (entry.Key.GetProperty("TypeId").GetString() != "Foreign")
                    continue;

                if (!entry.Key.TryGetProperty("ReferencedKeyId", out var cited) || !held.Contains(cited.GetGuid()))
                    problems.Add(Label(store, entry) + " cites no key the store holds");
            }
        }

        problems.ShouldBeEmpty();
    }

    [Fact]
    public void The_id_of_a_key_is_the_value_SQL_Server_gives_for_the_same_text()
    {
        // SELECT CAST(HASHBYTES('MD5', N'app.Customer.PK_Customer') AS UNIQUEIDENTIFIER) on SQL Server 2022: the text read as UTF-16, the hash as a GUID.
        SchemaKey.IdOf("app", "Customer", "PK_Customer").ShouldBe(Guid.Parse("63841E4D-27E4-AE77-C1C0-B7BD44B4D88D"));
    }
}
