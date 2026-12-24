using System.Collections.Generic;
using Fdw.Services.Etl.Graphs;
using Fdw.Services.Etl.Transforms;

namespace Fdw.Services.Data.Tests.Pushdown;

/// <summary>The graphs the equivalence tests read (FDW-6969): each over the tables of <see cref="PushdownShopStore"/>, in data store "Shop".</summary>
public static class PushdownGraphs
{
    /// <summary>The name of the path every source of these graphs states, and the one path <see cref="PushdownShopStore"/> declares: a join and a union state the path of each container they read (FDW-8945), and the store holds the container in that path.</summary>
    public const string PathName = "main";

    /// <summary>Gets the end of a read of <see cref="Join"/>.</summary>
    public static GraphEnd JoinEnd { get; } = new("join", "output");

    /// <summary>Gets the end of a read of <see cref="Chained"/>.</summary>
    public static GraphEnd ChainEnd { get; } = new("j2", "output");

    /// <summary>Gets the end of a read of <see cref="Lookup"/>.</summary>
    public static GraphEnd LookupEnd { get; } = new("lookup", "output");

    /// <summary>Gets the end of a read of <see cref="Union"/>.</summary>
    public static GraphEnd UnionEnd { get; } = new("union", "output");

    /// <summary>Two tables joined on key pairs by a join kind, the right side's fields under <c>r_</c>.</summary>
    public static GraphPipelineConfiguration Join(string kind, string left, string right, string[] leftKeys, string[] rightKeys) =>
        Graph(
            [Source("left", left), Source("right", right), MergeJoin("join", kind, "r_", leftKeys, rightKeys)],
            [Line("left", "join", "left"), Line("right", "join", "right")]);

    /// <summary>
    /// Orders joined to customers, then to regions by the customer's region; with <paramref name="filtered"/>, a filter (a component no store runs)
    /// stands between the two joins.
    /// </summary>
    public static GraphPipelineConfiguration Chained(bool filtered)
    {
        List<PipelineComponentConfiguration> components =
            [Source("o", "orders"), Source("c", "customers"), MergeJoin("j1", "Inner", "c_", ["CustomerId"], ["Id"]), Source("r", "regions"),
             MergeJoin("j2", "LeftOuter", "g_", ["c_RegionId"], ["Id"])];
        List<PipelineLinkConfiguration> links = [Line("o", "j1", "left"), Line("c", "j1", "right"), Line("r", "j2", "right")];
        if (filtered)
        {
            var filter = new PipelineComponentConfiguration { Name = "f", ComponentType = "Filter" };
            filter.Stages.Add(new PipelineTransformConfiguration { Name = "f", OperationType = "Filter", FilterExpression = "Total >= 0", IsEnabled = true });
            components.Add(filter);
            links.AddRange([Line("j1", "f", "input"), Line("f", "j2", "left")]);
        }
        else
        {
            links.Add(Line("j1", "j2", "left"));
        }

        return Graph(components, links);
    }

    /// <summary>Orders looking up their customer's name; an order with no customer leaves by the unmatched output, which is dropped.</summary>
    public static GraphPipelineConfiguration Lookup()
    {
        var lookup = new PipelineComponentConfiguration { Name = "lookup", ComponentType = "Lookup", BatchSize = 2, UnmatchedOutput = "nomatch" };
        lookup.Columns.Add(new PipelineComponentColumnConfiguration { SettingName = "keys", Ordinal = 0, ColumnName = "CustomerId" });
        lookup.Columns.Add(new PipelineComponentColumnConfiguration { SettingName = "referenceKeys", Ordinal = 0, ColumnName = "Id" });
        lookup.Fields.Add(new PipelineComponentFieldConfiguration { SettingName = "bring", Ordinal = 0, TargetField = "CustomerName", SourceField = "Name" });
        var graph = Graph(
            [Source("orders", "orders"), Source("customers", "customers"), lookup],
            [Line("orders", "lookup", "input"), Line("customers", "lookup", "reference")]);
        graph.DroppedOutputs.Add(new PipelineDroppedOutputConfiguration { ComponentName = "lookup", OutputName = "nomatch" });
        return graph;
    }

    /// <summary>The orders and the archived orders stacked.</summary>
    public static GraphPipelineConfiguration Union() =>
        Graph(
            [Source("a", "orders"), Source("b", "archive"), new PipelineComponentConfiguration { Name = "union", ComponentType = "UnionAll" }],
            [Line("a", "union", "a"), Line("b", "union", "b")]);

    private static GraphPipelineConfiguration Graph(IEnumerable<PipelineComponentConfiguration> components, IEnumerable<PipelineLinkConfiguration> links)
    {
        var graph = new GraphPipelineConfiguration { Name = "Shop", LinkCapacity = 2, IsEnabled = true };
        foreach (var component in components)
            graph.Components.Add(component);
        foreach (var link in links)
            graph.Links.Add(link);
        return graph;
    }

    /// <summary>
    /// Two tables of two data stores joined (FDW-6970): the left from data store "Shop", the right from data store "Warehouse", on key pairs by a join
    /// kind, the right side's fields under <c>r_</c>.
    /// </summary>
    public static GraphPipelineConfiguration JoinAcrossStores(string kind, string left, string right, string[] leftKeys, string[] rightKeys) =>
        Graph(
            [Source("left", "Shop", left), Source("right", "Warehouse", right), MergeJoin("join", kind, "r_", leftKeys, rightKeys)],
            [Line("left", "join", "left"), Line("right", "join", "right")]);

    /// <summary>The orders of data store "Shop" and the archived orders of data store "Warehouse" stacked (FDW-6970).</summary>
    public static GraphPipelineConfiguration UnionAcrossStores() =>
        Graph(
            [Source("a", "Shop", "orders"), Source("b", "Warehouse", "archive"), new PipelineComponentConfiguration { Name = "union", ComponentType = "UnionAll" }],
            [Line("a", "union", "a"), Line("b", "union", "b")]);

    private static PipelineComponentConfiguration Source(string name, string table) => Source(name, "Shop", table);

    private static PipelineComponentConfiguration Source(string name, string dataStore, string table) =>
        new() { Name = name, ComponentType = "ContainerSource", DataStoreName = dataStore, PathName = PathName, ContainerName = table, BatchSize = 2 };

    private static PipelineComponentConfiguration MergeJoin(string name, string kind, string prefix, string[] leftKeys, string[] rightKeys)
    {
        var join = new PipelineComponentConfiguration { Name = name, ComponentType = "MergeJoin", JoinKind = kind, RightPrefix = prefix, BatchSize = 2 };
        for (var index = 0; index < leftKeys.Length; index++)
        {
            join.Columns.Add(new PipelineComponentColumnConfiguration { SettingName = "leftKeys", Ordinal = index, ColumnName = leftKeys[index] });
            join.Columns.Add(new PipelineComponentColumnConfiguration { SettingName = "rightKeys", Ordinal = index, ColumnName = rightKeys[index] });
        }

        return join;
    }

    private static PipelineLinkConfiguration Line(string from, string to, string input) =>
        new() { FromComponent = from, FromOutput = "output", ToComponent = to, ToInput = input };
}
