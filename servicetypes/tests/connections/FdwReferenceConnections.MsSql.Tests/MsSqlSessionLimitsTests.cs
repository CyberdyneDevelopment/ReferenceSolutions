using System;
using System.Collections.Generic;
using Fdw.ServiceTypes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.MsSql.Tests;

/// <summary>The host's settings for limited sessions, and how long an answer of the reach check is kept (FDW-10829).</summary>
[Collection(nameof(MsSqlTestCollection))]
public sealed class MsSqlSessionLimitsTests
{
    private const string Key = MsSqlSessionSettings.Section + ":" + MsSqlSessionSettings.Listed;

    private static readonly Guid Id = Guid.Parse("10829000-0000-0000-0000-000000000002");

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public void NoConnectionIsListedUntilTheOperatorListsIt()
    {
        var listed = MsSqlSessionSettings.ListedConnections(Host([]), new MsSqlConnectionType(), NullLogger.Instance);

        listed.IsSuccess.ShouldBeTrue(listed.CurrentMessage);
        listed.Value.ShouldNotBeNull().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(Key)]
    [InlineData(Key + ":0")]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public void TheHostsConfigurationListsConnectionsById(string key)
    {
        var listed = MsSqlSessionSettings.ListedConnections(
            Host(new Dictionary<string, string?>(StringComparer.Ordinal) { [key] = $"{Id:D}" }), new MsSqlConnectionType(), NullLogger.Instance);

        listed.Value.ShouldBe([Id]);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public void ANameInTheListIsRefused()
    {
        var listed = MsSqlSessionSettings.ListedConnections(
            Host(new Dictionary<string, string?>(StringComparer.Ordinal) { [Key + ":0"] = "Warehouse" }), new MsSqlConnectionType(), NullLogger.Instance);

        listed.IsFailure.ShouldBeTrue();
        listed.Messages[0].Code.ShouldBe("MSSQL-60834");
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Security")]
    public void AnAnswerIsKeptForItsTimeAndForItsConnectionStringAlone()
    {
        var clock = new StepClock();
        var limits = new MsSqlSessionLimits(TimeSpan.FromSeconds(300), [], clock);
        limits.Keep(Id, "Server=a", limited: true);

        limits.Kept(Id, "Server=a").ShouldBe(true);
        limits.Kept(Id, "Server=b").ShouldBeNull();
        clock.Now = TimeSpan.FromSeconds(300);
        limits.Kept(Id, "Server=a").ShouldBeNull();
    }

    private static IHostApplicationBuilder Host(Dictionary<string, string?> values)
    {
        var configuration = new ConfigurationManager();
        configuration.AddInMemoryCollection(values);
        var host = new Mock<IHostApplicationBuilder>();
        host.SetupGet(h => h.Configuration).Returns(configuration);
        return host.Object;
    }

    private sealed class StepClock : TimeProvider
    {
        public TimeSpan Now { get; set; }

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => Now.Ticks;
    }
}
