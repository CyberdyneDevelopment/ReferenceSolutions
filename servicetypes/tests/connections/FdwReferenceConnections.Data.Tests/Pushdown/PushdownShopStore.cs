using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Commands.Data.Abstractions;
using Fdw.Data.Abstractions;
using Fdw.Data.RowSources.Abstractions;
using Fdw.Results;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Etl.Abstractions.Flow;
using Fdw.Services.Etl.Flow;
using Fdw.Services.Etl.Graphs;
using Fdw.Services.Etl.Graphs.Building;
using Fdw.Services.Etl.Graphs.Planning;
using Fdw.Services.Etl.Pipelines.Loads;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fdw.Services.Data.Tests.Pushdown;

/// <summary>
/// A real store holding the four tables of a shop, its containers, and the two gateways a Graph data set read goes through (FDW-6969): one that
/// describes the store to the planner, so a same-store join is pushed into the store, and one that does not, so every component runs in memory. Both
/// read through the same connection and the data gateway's own stable read, so the two runs differ only in where the joins run.
/// </summary>
/// <remarks>
/// Each table's rows are written in key order. Every store reads a table with no stated order in its key order here (SQLite by its row id, SQL Server by
/// its clustered key, PostgreSQL by insertion into a fresh table), which is the order the in-memory sources give and the pushed query states.
/// </remarks>
public abstract class PushdownShopStore : IAsyncDisposable
{
    /// <summary>The tables and their rows, in a statement every store reads; the table and column names are quoted by each store's own DDL.</summary>
    public static readonly IReadOnlyList<(string Table, string[] Columns, object[][] Rows)> Tables =
    [
        ("customers", ["Id", "Name", "RegionId"], [[1, "Ada", 10], [2, "Bob", 20], [3, "Cy", 10], [4, "Dee", 30]]),
        ("regions", ["Id", "Title"], [[10, "North"], [20, "South"]]),
        ("orders", ["Id", "CustomerId", "RegionId", "Total"], [[1, 1, 10, 5], [2, 1, 10, 7], [3, 2, 20, 9], [4, 99, 10, 3], [5, 3, 20, 4]]),
        ("archive", ["Id", "CustomerId", "RegionId", "Total"], [[100, 2, 20, 1], [101, 4, 30, 2]]),
    ];

    private readonly Guid _storeId = Guid.CreateVersion7();

    private readonly Dictionary<string, IDataContainer> _containers = new(StringComparer.Ordinal);
    private readonly List<IDataConnection> _opened = [];

    /// <summary>Initializes a new instance of the <see cref="PushdownShopStore"/> class.</summary>
    /// <param name="dataStoreName">The data store name a graph's sources name this store by.</param>
    protected PushdownShopStore(string dataStoreName)
    {
        DataStoreName = dataStoreName;
    }

    /// <summary>Gets the data store name a graph's sources name this store by.</summary>
    public string DataStoreName { get; }

    /// <summary>Gets whether the store is reachable here; a store that needs a server is not when its connection string is not set.</summary>
    public abstract bool Available { get; }

    /// <summary>Gets why the store is not reachable, for a visible skip.</summary>
    public abstract string NotAvailable { get; }

    /// <summary>Gets the data type name a whole-number column of the store reads as.</summary>
    protected abstract string WholeNumberType { get; }

    /// <summary>Creates the tables with their rows and opens the connection the reads go through.</summary>
    public async Task Open()
    {
        if (!Available)
            return;

        await Create(TestContext.Current.CancellationToken);
        var path = new Mock<IDataNodePath>();
        path.Setup(p => p.Name).Returns(PushdownGraphs.PathName);
        var store = new Mock<IDataStore>();
        store.Setup(s => s.Name).Returns(DataStoreName);
        store.Setup(s => s.Paths).Returns([path.Object]);
        path.Setup(p => p.Store).Returns(store.Object);
        foreach (var (table, columns, _) in Tables)
        {
            Add(path.Object, table, columns);
        }

        path.Setup(p => p.Containers).Returns([.. _containers.Values]);
    }

    /// <summary>Runs a graph's read through a gateway, planned as the Graph data set runner plans it, and collects the rows its end sends.</summary>
    /// <param name="graph">The graph.</param>
    /// <param name="end">Where the read takes its rows.</param>
    /// <param name="planned">Whether the gateway describes the store to the planner.</param>
    /// <returns>The plan, the run's outcome and the rows, in the order they arrived.</returns>
    public Task<(GraphPushdownPlan Plan, IGenericResult Ran, List<IDictionary<string, object?>> Rows)> Read(
        GraphPipelineConfiguration graph, GraphEnd end, bool planned) =>
        Read(graph, end, Gateway([this], planned), null);

    /// <summary>
    /// Runs a graph's read through a gateway, planned as the Graph data set runner plans it, with its federated reads let run by a gate when one is given
    /// (FDW-6970), and collects the rows its end sends.
    /// </summary>
    /// <param name="graph">The graph.</param>
    /// <param name="end">Where the read takes its rows.</param>
    /// <param name="gateway">The gateway its sources read through.</param>
    /// <param name="gate">The gate its federated reads wait at; null runs every read at once.</param>
    /// <returns>The plan, the run's outcome and the rows, in the order they arrived.</returns>
    public static async Task<(GraphPushdownPlan Plan, IGenericResult Ran, List<IDictionary<string, object?>> Rows)> Read(
        GraphPipelineConfiguration graph, GraphEnd end, IDataGateway gateway, FlowReadGateSettings? gate)
    {
        var rows = new List<IDictionary<string, object?>>();
        var plan = await GraphPushdownPlanner.Plan(graph, gateway, end, NullLogger.Instance, TestContext.Current.CancellationToken);
        // The join choice these graphs run with in memory (FDW-8053): ignore case. Their joins are on numeric keys, which no choice changes.
        var context = new FlowBuildContext(
            graph.Name, graph.Id, Guid.NewGuid(), gateway, new PipelineLoadExecutor(new LoadTargetResolver(null, null), null, null, NullLogger.Instance), null,
            DateTimeOffset.UtcNow, new Dictionary<string, object?>(StringComparer.Ordinal), [], NullLogger.Instance, TimeSpan.Zero, 0, GenericResult<bool>.Success(true), FlowBuildContributions.None);
        var terminal = new GraphReadTerminal(end.Component, end.Output, (batch, _) =>
        {
            rows.AddRange(batch.Rows);
            return Task.FromResult<IGenericResult>(GenericResult.Success());
        });
        var built = gate is { } settings
            ? GraphFlowBuilder.BuildRead(graph, context, terminal, plan, new FlowReadGate(settings, plan.FederatedReads.Count(read => read.BuildSide)))
            : GraphFlowBuilder.BuildRead(graph, context, terminal, plan);
        built.IsSuccess.ShouldBeTrue(built.CurrentMessage);
        var variables = GraphVariables.Declare(graph, null, NullLogger.Instance);
        variables.IsSuccess.ShouldBeTrue(variables.CurrentMessage);
        var ran = await built.Value.ShouldNotBeNull().Run(
            new FlowStepContext(variables.Value.ShouldNotBeNull(), new FlowExecutor(), new FlowRunOptions { LinkCapacity = 2 }, null, null),
            TestContext.Current.CancellationToken);
        return (plan, ran, rows);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        foreach (var connection in _opened)
        {
            (connection as IDisposable)?.Dispose();
        }

        if (Available)
            await Drop(CancellationToken.None);

        GC.SuppressFinalize(this);
    }

    /// <summary>Creates the tables with their rows.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task.</returns>
    protected abstract Task Create(CancellationToken cancellationToken);

    /// <summary>Opens a connection to the store, one per read as a host's connection provider gives one: the in-memory run reads several tables at once.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The connection.</returns>
    protected abstract Task<IDataConnection> Connect(CancellationToken cancellationToken);

    /// <summary>Drops what <see cref="Create"/> made.</summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task.</returns>
    protected abstract Task Drop(CancellationToken cancellationToken);

    /// <summary>Writes the statements that create each table, with its whole-number key, and insert its rows in key order.</summary>
    /// <param name="table">How the store names a table: quoted, and qualified as it needs.</param>
    /// <param name="column">How the store quotes a column.</param>
    /// <param name="wholeNumber">The store's whole-number column type.</param>
    /// <param name="text">The store's text column type.</param>
    /// <returns>The statements, one per table and one per row.</returns>
    protected static IEnumerable<string> Statements(Func<string, string> table, Func<string, string> column, string wholeNumber, string text)
    {
        foreach (var (name, columns, rows) in Tables)
        {
            var declared = columns.Select(field => $"{column(field)} {(rows[0][Array.IndexOf(columns, field)] is string ? text : wholeNumber)} NOT NULL");
            yield return $"CREATE TABLE {table(name)} ({string.Join(", ", declared)}, PRIMARY KEY ({column("Id")}))";
            foreach (var row in rows)
            {
                yield return $"INSERT INTO {table(name)} ({string.Join(", ", columns.Select(column))}) VALUES ({string.Join(", ", row.Select(Literal))})";
            }
        }
    }

    private static string Literal(object value) => value is string text ? $"'{text}'" : Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;

    /// <summary>Gets the path a table of the store is stored at.</summary>
    /// <param name="table">The table.</param>
    /// <returns>The path.</returns>
    protected abstract IPath PathOf(string table);

    // Every read of a container goes through the data gateway's own stable read on the store's connection; with planning, the gateway also
    // describes each container the way both data gateways do.
    /// <summary>A gateway over one or more stores: each read goes to the store its target names, as a host's data gateway sends it to that store's connection.</summary>
    /// <param name="stores">The stores, each under its own data store name.</param>
    /// <param name="planned">Whether the gateway describes the stores to the planner.</param>
    /// <returns>The gateway.</returns>
    public static IDataGateway Gateway(IReadOnlyList<PushdownShopStore> stores, bool planned)
    {
        PushdownShopStore StoreOf(DataStoreTarget target) => stores.Single(store => string.Equals(store.DataStoreName, target.DataStore, StringComparison.OrdinalIgnoreCase));

        var gateway = new Mock<IDataGateway>(MockBehavior.Strict);
        gateway
            .Setup(g => g.OpenRecordSource(It.IsAny<IDataCommand>(), It.IsAny<DataStoreTarget>(), It.IsAny<CancellationToken>()))
            .Returns((IDataCommand command, DataStoreTarget target, CancellationToken token) => StoreOf(target).Open(command, target, token));
        if (planned)
        {
            gateway.As<IPushdownPlanningGateway>()
                .Setup(g => g.Describe(It.IsAny<DataStoreTarget>(), It.IsAny<CancellationToken>()))
                .Returns((DataStoreTarget target, CancellationToken token) => StoreOf(target).Describe(target, token));
        }

        return gateway.Object;
    }

    private async Task<IGenericResult<IRecordSource<DataRecord>>> Open(IDataCommand command, DataStoreTarget target, CancellationToken cancellationToken)
    {
        var connection = await Opened(cancellationToken);
        return await StableRead.OpenContainer(
            command,
            _containers[target.Container],
            connection,
            (page, pageToken) => connection.Execute<IEnumerable<Dictionary<string, object?>>>(page, _containers[target.Container], pageToken),
            $"container '{target.Container}'",
            NullLogger.Instance,
            cancellationToken);
    }

    private async Task<IGenericResult<PushdownContainer>> Describe(DataStoreTarget target, CancellationToken cancellationToken) =>
        GenericResult<PushdownContainer>.Success(PushdownContainers.Of(_storeId, _containers[target.Container], await Opened(cancellationToken)));

    private async Task<IDataConnection> Opened(CancellationToken cancellationToken)
    {
        var connection = await Connect(cancellationToken);
        lock (_opened)
        {
            _opened.Add(connection);
        }

        return connection;
    }

    private void Add(IDataNodePath parent, string table, string[] columns)
    {
        IField[] fields = [.. columns.Select((column, ordinal) => Field(column, string.Equals(column, "Name", StringComparison.Ordinal) || string.Equals(column, "Title", StringComparison.Ordinal) ? "String" : WholeNumberType, ordinal))];
        var schema = new Mock<IContainerSchema>();
        schema.Setup(s => s.Fields).Returns(fields);
        schema.Setup(s => s.GetReturnedFields(It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<bool>())).Returns(fields);

        var local = new Mock<IDataField>();
        local.Setup(f => f.Name).Returns("Id");
        var keyField = new Mock<IContainerKeyField>();
        keyField.Setup(k => k.LocalField).Returns(local.Object);
        var key = new Mock<IContainerKey>();
        key.Setup(k => k.KeyName).Returns($"PK_{table}");
        key.Setup(k => k.KeyType).Returns(new PrimaryKeyType());
        key.Setup(k => k.KeyFields).Returns([keyField.Object]);

        var container = new Mock<IDataContainer>();
        container.Setup(c => c.Name).Returns(table);
        container.As<IStorageContainer>().Setup(c => c.Name).Returns(table);
        container.Setup(c => c.Parent).Returns(parent);
        container.As<IStorageContainer>().Setup(c => c.Path).Returns(PathOf(table));
        // A table states the operations a connection may run on it; the store's reads are queries (the operation rule asks before each translate).
        container.As<IStorageContainer>().Setup(c => c.SupportedOperations).Returns(["Query"]);
        container.Setup(c => c.Schema).Returns(schema.Object);
        container.Setup(c => c.Metadata).Returns(new Dictionary<string, object>(StringComparer.Ordinal));
        container.Setup(c => c.Keys).Returns([key.Object]);
        container.Setup(c => c.ReferencingKeys).Returns(GenericResult<IReadOnlyList<ReferencingKeyBinding>>.Success([]));
        _containers[table] = container.Object;
    }

    // A field of a real container is both a schema field and a data field: the cursor builds its records over the data fields (FDW-6970).
    private static IField Field(string name, string type, int ordinal)
    {
        var field = new Mock<IField>();
        field.Setup(f => f.Name).Returns(name);
        field.Setup(f => f.FieldType).Returns(new SimpleFieldType { TypeName = "Object", ClrType = typeof(object) });
        field.Setup(f => f.ExplicitType).Returns(DataTypes.ByName(type));
        field.Setup(f => f.IsIdentity).Returns(false);
        field.Setup(f => f.IsComputed).Returns(false);
        field.Setup(f => f.IsSystemProvided).Returns(false);
        var data = field.As<IDataField>();
        data.Setup(f => f.Name).Returns(name);
        data.Setup(f => f.ExplicitType).Returns(DataTypes.ByName(type));
        data.Setup(f => f.Ordinal).Returns(ordinal);
        data.Setup(f => f.IsNullable).Returns(false);
        return field.Object;
    }
}
