using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Fdw.Services.Etl.Graphs;
using Fdw.Services.Etl.Graphs.Planning;

namespace Fdw.Services.Data.Tests.Pushdown;

/// <summary>
/// Equivalence on a real store (FDW-6969): the same Graph data set read run in memory and pushed into the store returns the same rows in the same order
/// (each row's fields in the same order) for each join kind, a right join stated as a left join with its inputs swapped, a two-pair join, a join chained to a join, a lookup and a union,
/// and a component the store cannot run ends what is pushed. Each store runs the same tests.
/// </summary>
/// <typeparam name="TStore">The store.</typeparam>
public abstract class PushdownEquivalenceTestsBase<TStore> : IAsyncLifetime
    where TStore : PushdownShopStore, new()
{
    private readonly TStore _store = new();

    /// <inheritdoc />
    public ValueTask InitializeAsync() => new(_store.Open());

    /// <inheritdoc />
    public ValueTask DisposeAsync() => _store.DisposeAsync();

    [Theory]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    [InlineData("Inner")]
    [InlineData("LeftOuter")]
    [InlineData("FullOuter")]
    public async Task AJoinOfTwoTablesReturnsTheSameRowsInTheSameOrderPushedAsInMemory(string kind)
    {
        await SameBothWays(PushdownGraphs.Join(kind, "orders", "customers", ["CustomerId"], ["Id"]), PushdownGraphs.JoinEnd);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ARightJoinStatedAsALeftJoinWithItsInputsSwappedIsTheSameBothWays()
    {
        await SameBothWays(PushdownGraphs.Join("LeftOuter", "customers", "orders", ["Id"], ["CustomerId"]), PushdownGraphs.JoinEnd);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ATwoPairJoinIsTheSameBothWays()
    {
        await SameBothWays(PushdownGraphs.Join("Inner", "orders", "customers", ["CustomerId", "RegionId"], ["Id", "RegionId"]), PushdownGraphs.JoinEnd);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task AJoinChainedToAJoinIsOneQueryAndTheSameBothWays()
    {
        var plan = await SameBothWays(PushdownGraphs.Chained(filtered: false), PushdownGraphs.ChainEnd);

        plan.Pushed.Single().Members.Count.ShouldBe(5);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task AComponentTheStoreCannotRunEndsThePushedPartAndTheRowsAreTheSame()
    {
        var plan = await SameBothWays(PushdownGraphs.Chained(filtered: true), PushdownGraphs.ChainEnd);

        plan.Pushed.Single().Top.ShouldBe("j1");
        plan.InMemory.Single().Component.ShouldBe("j2");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ALookupIsTheSameBothWays()
    {
        await SameBothWays(PushdownGraphs.Lookup(), PushdownGraphs.LookupEnd);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task AUnionHoldsTheSameRowsBothWaysAndKeepsEachInputsOrder()
    {
        RequireStore();
        var inMemory = await _store.Read(PushdownGraphs.Union(), PushdownGraphs.UnionEnd, planned: false);
        var pushed = await _store.Read(PushdownGraphs.Union(), PushdownGraphs.UnionEnd, planned: true);

        inMemory.Ran.IsSuccess.ShouldBeTrue(inMemory.Ran.CurrentMessage);
        pushed.Ran.IsSuccess.ShouldBeTrue(pushed.Ran.CurrentMessage);
        pushed.Plan.Pushed.Count.ShouldBe(1, Reasons(pushed.Plan));
        // The in-memory union promises no order between its inputs, so the rows are compared by key; each input keeps its own key order both ways.
        Text(pushed.Rows.OrderBy(Id)).ShouldBe(Text(inMemory.Rows.OrderBy(Id)));
        pushed.Rows.Select(Id).ShouldBe([1L, 2L, 3L, 4L, 5L, 100L, 101L]);
    }

    private async Task<GraphPushdownPlan> SameBothWays(GraphPipelineConfiguration graph, GraphEnd end)
    {
        RequireStore();
        var inMemory = await _store.Read(graph, end, planned: false);
        var pushed = await _store.Read(graph, end, planned: true);

        inMemory.Ran.IsSuccess.ShouldBeTrue(inMemory.Ran.CurrentMessage);
        pushed.Ran.IsSuccess.ShouldBeTrue(pushed.Ran.CurrentMessage);
        inMemory.Plan.Pushed.ShouldBeEmpty();
        pushed.Plan.Pushed.Count.ShouldBe(1, Reasons(pushed.Plan));
        inMemory.Rows.ShouldNotBeEmpty();
        Text(pushed.Rows).ShouldBe(Text(inMemory.Rows));
        return pushed.Plan;
    }

    private void RequireStore()
    {
        if (!_store.Available)
            Assert.Skip(_store.NotAvailable);
    }

    private static string Reasons(GraphPushdownPlan plan) => string.Join("; ", plan.InMemory.Select(left => $"{left.Component}: {left.Reason}"));

    private static long Id(IDictionary<string, object?> row) => Convert.ToInt64(row["Id"], CultureInfo.InvariantCulture);

    // A row as text, its fields in the order the row holds them: two runs are the same only when each row has the same fields, in the same order,
    // with the same values (a right join stated as a left join with its inputs swapped included).
    private static List<string> Text(IEnumerable<IDictionary<string, object?>> rows) =>
        [.. rows.Select(row => string.Join("|", row.Select(field => $"{field.Key}={field.Value}")))];
}
