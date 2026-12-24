using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Fdw.Services.Etl.Flow;
using Fdw.Services.Etl.Graphs;

namespace Fdw.Services.Data.Tests.Pushdown;

/// <summary>
/// A Graph data set's join across two data stores (FDW-6970), on two real SQLite files: the planner pushes nothing and lists both reads as federated, the
/// right one as the build side, and the rows are the same, in the same order, whether the reads run at once or under the read gate at any degree, with or
/// without the build side first. A union across the stores holds the same rows either way.
/// </summary>
public sealed class CrossStoreReadGateTests : IAsyncLifetime
{
    private readonly SqlitePushdownShop _shop = new("Shop");
    private readonly SqlitePushdownShop _warehouse = new("Warehouse");

    public static TheoryData<string, int, bool> Settings()
    {
        var data = new TheoryData<string, int, bool>();
        foreach (var kind in new[] { "Inner", "LeftOuter", "FullOuter" })
        {
            data.Add(kind, 1, true);
            data.Add(kind, 1, false);
            data.Add(kind, 2, true);
        }

        return data;
    }

    /// <inheritdoc />
    public async ValueTask InitializeAsync()
    {
        await _shop.Open();
        await _warehouse.Open();
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await _shop.DisposeAsync();
        await _warehouse.DisposeAsync();
    }

    [Theory]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    [MemberData(nameof(Settings))]
    public async Task AJoinAcrossTwoStoresGivesTheSameRowsWhateverTheGateSays(string kind, int degree, bool buildSideFirst)
    {
        var graph = PushdownGraphs.JoinAcrossStores(kind, "orders", "customers", ["CustomerId"], ["Id"]);
        var gateway = PushdownShopStore.Gateway([_shop, _warehouse], planned: true);

        var free = await PushdownShopStore.Read(graph, PushdownGraphs.JoinEnd, gateway, null);
        var gated = await PushdownShopStore.Read(graph, PushdownGraphs.JoinEnd, gateway, new FlowReadGateSettings(degree, buildSideFirst));

        free.Ran.IsSuccess.ShouldBeTrue(free.Ran.CurrentMessage);
        gated.Ran.IsSuccess.ShouldBeTrue(gated.Ran.CurrentMessage);
        gated.Plan.Pushed.ShouldBeEmpty();
        gated.Plan.FederatedReads.Select(read => (read.Component, read.BuildSide)).ShouldBe([("left", false), ("right", true)], ignoreOrder: true);
        free.Rows.ShouldNotBeEmpty();
        Text(gated.Rows).ShouldBe(Text(free.Rows));
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task AUnionAcrossTwoStoresHoldsTheSameRowsUnderTheGate()
    {
        var graph = PushdownGraphs.UnionAcrossStores();
        var gateway = PushdownShopStore.Gateway([_shop, _warehouse], planned: true);

        var free = await PushdownShopStore.Read(graph, PushdownGraphs.UnionEnd, gateway, null);
        var gated = await PushdownShopStore.Read(graph, PushdownGraphs.UnionEnd, gateway, new FlowReadGateSettings(1, false));

        gated.Ran.IsSuccess.ShouldBeTrue(gated.Ran.CurrentMessage);
        gated.Plan.FederatedReads.Count.ShouldBe(2);
        Text(gated.Rows.OrderBy(Id)).ShouldBe(Text(free.Rows.OrderBy(Id)));
    }

    private static long Id(IDictionary<string, object?> row) => Convert.ToInt64(row["Id"], CultureInfo.InvariantCulture);

    // A row as text, its fields in the order the row holds them.
    private static List<string> Text(IEnumerable<IDictionary<string, object?>> rows) =>
        [.. rows.Select(row => string.Join("|", row.Select(field => $"{field.Key}={field.Value}")))];
}
