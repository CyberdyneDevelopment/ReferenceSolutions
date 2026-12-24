using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Fdw.Services.Data;
using Fdw.Services.Data.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Xunit;

namespace Reference.Scheduler.Server.Tests;

/// <summary>
/// The databases the host opens come from its slot file, not from its <c>configurationSchema.json</c> (FDW-8427, FDW-5716). Both copies of an app run at once on VM 104
/// and each is started with <c>APP_SLOT_FILE</c> set to its own slot's file; a name the schema states literally is the same name on both, so slot b opens the live
/// databases. These tests load the host's own schema under a slot file that maps the logical names to other names and read the database each connection resolves to.
/// </summary>
/// <remarks>
/// What this proves and what it does not: the names are read from the connection configurations the loader hands the host's connection factory, which is what the
/// host opens a connection with; no connection is opened here (that needs the databases). The start of a built host under a slot-b file is build-agent's start check.
/// </remarks>
[Collection("HostSchemaEnvironment")]
public sealed class SlotSchemaTests
{
    /// <summary>A literal database name in the schema is not one the probe slot file maps, so it fails here.</summary>
    [Fact]
    public void EveryDatabaseTheHostOpensIsTheOneItsSlotFileMaps()
    {
        using var scope = SlotFileScope.OnAProbe();

        var opened = OpenedDatabases(LoadHostSchema());

        opened.ShouldNotBeEmpty("the host's schema declares no database connection, so this guard proves nothing");
        foreach (var (connection, database) in opened)
        {
            SlotFileScope.ProbeNames.Values.ShouldContain(
                database,
                $"the connection '{connection}' opens the database '{database}', which its slot file does not map: a database name in the schema is a literal, so a copy started on another slot opens this one");
        }
    }

    /// <summary>Every logical name the host's schema states is one the probe slot file was asked to map, and each is used by a connection.</summary>
    [Fact]
    public void EveryDatabaseTheSlotFileMapsIsOpenedByAConnection()
    {
        using var scope = SlotFileScope.OnAProbe();

        var opened = OpenedDatabases(LoadHostSchema()).Select(entry => entry.Database).ToHashSet(StringComparer.Ordinal);

        opened.ShouldBe(SlotFileScope.ProbeNames.Values.ToHashSet(StringComparer.Ordinal), ignoreOrder: true);
    }

    /// <summary>The live copy (slot a) opens the live databases: its slot file maps each logical name to itself.</summary>
    [Fact]
    public void OnTheLiveSlotTheHostOpensTheLiveDatabases()
    {
        using var scope = SlotFileScope.OnSlotA();

        var opened = OpenedDatabases(LoadHostSchema()).Select(entry => entry.Database).ToHashSet(StringComparer.Ordinal);

        opened.ShouldBe(SlotFileScope.LiveNames.Values.ToHashSet(StringComparer.Ordinal), ignoreOrder: true);
    }

    /// <summary>With no slot file the host does not start on a default database: the load is refused and says which names it needs.</summary>
    [Fact]
    public void WithNoSlotFileTheSchemaIsRefusedAndNamesTheMissingKeys()
    {
        using var scope = SlotFileScope.WithoutASlotFile();

        var loaded = ConfigurationSchemaLoader.Load(SchemaPath(), NullLogger.Instance);

        loaded.IsFailure.ShouldBeTrue("the schema loaded with no slot file, so it states a database name that no slot file decides");
        var text = string.Join(" | ", loaded.Messages.Select(message => message.Message));
        foreach (var logical in SlotFileScope.LiveNames.Keys)
            text.ShouldContain($"databases__{logical}", Case.Sensitive);
    }

    // The schema the host ships, loaded under the scope the test opened.
    private static ConfigurationSchema LoadHostSchema()
    {
        var loaded = ConfigurationSchemaLoader.Load(SchemaPath(), NullLogger.Instance);
        loaded.IsSuccess.ShouldBeTrue(string.Join(" | ", loaded.Messages.Select(message => $"{message.Code}: {message.Message}")));
        return loaded.Value.ShouldNotBeNull();
    }

    private static string SchemaPath()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "configurationSchema.json");
        File.Exists(path).ShouldBeTrue($"the host ships no configurationSchema.json at '{path}'");
        return path;
    }

    // The database each connection of the schema resolves to, read from the configuration the loader built for it (what the connection factory opens a connection with),
    // by the property every database connection kind states, so the test does not depend on one connection kind.
    private static List<(string Connection, string Database)> OpenedDatabases(ConfigurationSchema schema)
    {
        var opened = new List<(string, string)>();
        foreach (var connection in schema.Connections)
        {
            using var document = JsonSerializer.SerializeToDocument(connection, connection.GetType());
            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (string.Equals(property.Name, "Database", StringComparison.OrdinalIgnoreCase) && property.Value.ValueKind == JsonValueKind.String)
                    opened.Add((connection.Name, property.Value.GetString() ?? string.Empty));
            }
        }

        return opened;
    }
}
