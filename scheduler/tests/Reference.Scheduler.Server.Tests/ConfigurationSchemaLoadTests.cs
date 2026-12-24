using System;
using System.IO;
using System.Linq;
using Fdw.Services.Data;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Xunit;

namespace Reference.Scheduler.Server.Tests;

/// <summary>
/// The host's own <c>configurationSchema.json</c> loads (FDW-6804): the file the host ships is read through the same call the
/// configuration gateway makes at startup, so a key no class binds (DATA-61147) stops at the build, not at the host's first start.
/// </summary>
[Collection("HostSchemaEnvironment")]
public sealed class ConfigurationSchemaLoadTests
{
    /// <summary>The schema file the host copies to its output loads, or the test fails with the loader's own refusal.</summary>
    [Fact]
    public void TheConfigurationSchemaTheHostShipsLoads()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "configurationSchema.json");
        File.Exists(path).ShouldBeTrue($"the host ships no configurationSchema.json at '{path}'");

        // Why a scope: the schema names its databases through the slot placeholder (FDW-8427) and a tier above internal carries ${FDW_CONFIG_SERVER}; a CI test job has
        // neither the slot file the service manager gives a copy on VM 104 nor that environment, so the test states both for the length of the load (the live copy's slot file).
        using var scope = SlotFileScope.OnSlotA();

        var loaded = ConfigurationSchemaLoader.Load(path, NullLogger.Instance);

        loaded.IsSuccess.ShouldBeTrue(string.Join(" | ", loaded.Messages.Select(message => $"{message.Code}: {message.Message}")));
    }
}
