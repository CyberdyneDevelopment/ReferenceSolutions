using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Fdw.Services.Data.Configuration;
using Fdw.Services.Data.Slots;

namespace Reference.Scheduler.Server.Tests;

/// <summary>
/// The environment a host's <c>configurationSchema.json</c> is loaded under: a slot file, as the service manager gives a copy on VM 104 through
/// <c>APP_SLOT_FILE</c> (FDW-8427), and the one value the tiers above internal take from the environment. The two variables are put back when the scope ends.
/// </summary>
/// <remarks>
/// Both are process-wide, so a test that opens a scope belongs to the <c>HostSchemaEnvironment</c> collection.
/// </remarks>
internal sealed class SlotFileScope : IDisposable
{
    private const string ConfigServerVariable = "FDW_CONFIG_SERVER";

    private readonly string? _slotFilePath;
    private readonly string? _roleFilePath;
    private readonly string? _previousSlotFile = Environment.GetEnvironmentVariable(SlotFile.EnvironmentVariableName);
    private readonly string? _previousConfigServer = Environment.GetEnvironmentVariable(ConfigServerVariable);

    private SlotFileScope(IReadOnlyDictionary<string, string>? databases)
    {
        // Why set here: the schema a tier above internal ships carries the placeholder ${FDW_CONFIG_SERVER} (the leak guard keeps the real server out of the
        // public tree) and the host's environment supplies it at its start; a CI test job has no such environment.
        Environment.SetEnvironmentVariable(ConfigServerVariable, "configuration-server.test");

        if (databases is null)
        {
            Environment.SetEnvironmentVariable(SlotFile.EnvironmentVariableName, null);
            return;
        }

        _slotFilePath = Path.Combine(Path.GetTempPath(), $"slot-{Guid.NewGuid():N}.json");

        // Infra writes a role_file into each slot's file, and the role file says live or standby; a host whose slot file states none does not start (DATA-61116). The copy these tests stand for is live.
        _roleFilePath = Path.Combine(Path.GetTempPath(), $"slot-role-{Guid.NewGuid():N}");
        File.WriteAllText(_roleFilePath, SlotRole.Live);
        File.WriteAllText(_slotFilePath, JsonSerializer.Serialize(new Dictionary<string, object>(StringComparer.Ordinal) { ["databases"] = databases, [SlotRole.SlotKey] = "a", [SlotRole.RoleFileKey] = _roleFilePath }));
        Environment.SetEnvironmentVariable(SlotFile.EnvironmentVariableName, _slotFilePath);
    }

    /// <summary>The slot file of the live copy (slot a): each logical database name maps to itself.</summary>
    public static SlotFileScope OnSlotA() => new(LiveNames);

    /// <summary>A slot file that maps each logical database name to another name, so a name the schema states literally cannot be taken for a mapped one.</summary>
    public static SlotFileScope OnAProbe() => new(ProbeNames);

    /// <summary>No slot file at all.</summary>
    public static SlotFileScope WithoutASlotFile() => new(null);

    /// <summary>The logical names the host's schema maps, and the names the live copy opens for them.</summary>
    public static IReadOnlyDictionary<string, string> LiveNames { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["devConfigurationDb"] = "devConfigurationDb",
        ["devAuthDb"] = "devAuthDb",
    };

    /// <summary>The names the probe slot file maps the logical names to; none of them is a live name.</summary>
    public static IReadOnlyDictionary<string, string> ProbeNames { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["devConfigurationDb"] = "slotprobe_Configuration",
        ["devAuthDb"] = "slotprobe_Auth",
    };

    public void Dispose()
    {
        Environment.SetEnvironmentVariable(SlotFile.EnvironmentVariableName, _previousSlotFile);
        Environment.SetEnvironmentVariable(ConfigServerVariable, _previousConfigServer);
        if (_slotFilePath is not null)
            File.Delete(_slotFilePath);
        if (_roleFilePath is not null)
            File.Delete(_roleFilePath);
    }
}
