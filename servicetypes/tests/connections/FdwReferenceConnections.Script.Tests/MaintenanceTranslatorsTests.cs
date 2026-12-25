using System;
using System.Linq;
using Fdw.Commands.Data;
using Fdw.Commands.Data.Abstractions;
using Fdw.Services.Connections.Abstractions;

namespace FdwReferenceConnections.Script.Tests;

/// <summary>What each database translates of the maintenance commands (FDW-10372). No server is involved: the plan is built and read, never run.</summary>
[Collection(nameof(ScriptTestCollection))]
public sealed class MaintenanceTranslatorsTests
{
    private static readonly MaintainedObject Hostile = new("dbo", "x]; DROP TABLE Teams; --");

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "CoreFramework")]
    public void SqlServerTranslatesEveryCommandAndPostgreSqlThoseItsServerCanDo()
    {
        MsSqlMaintenanceTranslators.All().Select(translator => translator.Name).OrderBy(name => name, StringComparer.Ordinal)
            .ShouldBe(["BackUpLog", "CycleErrorLog", "PurgeRows", "RebuildIndexes", "UpdateStatistics"]);
        PostgreSqlMaintenanceTranslators.All().Select(translator => translator.Name).OrderBy(name => name, StringComparer.Ordinal)
            .ShouldBe(["PurgeRows", "RebuildIndexes", "UpdateStatistics"]);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public void NoSettingIsWrittenIntoTheSql()
    {
        IMaintenanceCommand[] commands =
        [
            new RebuildIndexesCommand(false, [Hostile], 10, 30, 1, null),
            new UpdateStatisticsCommand(false, [Hostile], null),
            new PurgeRowsCommand(Hostile, "x'; DROP TABLE Teams; --", DateTimeOffset.UnixEpoch, null, 5, null),
            new BackUpLogCommand("x'; DROP TABLE Teams; --", null),
            new CycleErrorLogCommand(Hostile, null),
        ];

        var plans = MsSqlMaintenanceTranslators.All().Concat(PostgreSqlMaintenanceTranslators.All())
            .SelectMany(translator => commands.Select(translator.Plan))
            .Where(plan => plan is not null)
            .Select(plan => plan.ShouldNotBeNull())
            .ToList();

        plans.Count.ShouldBe(8);
        plans.ShouldAllBe(plan => !plan.Query.Text.Contains("DROP TABLE", StringComparison.Ordinal));
        plans.ShouldAllBe(plan => plan.Query.Parameters.Concat(plan.Parameters).Any());
    }
}
