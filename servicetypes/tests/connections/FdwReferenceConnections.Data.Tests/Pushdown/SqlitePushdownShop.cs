using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Data.Abstractions;
using Fdw.Data.Sqlite;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Connections.Sqlite;
using FdwReferenceConnections.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fdw.Services.Data.Tests.Pushdown;

/// <summary>The shop in a SQLite file of its own (FDW-6969): always available, removed afterwards.</summary>
public sealed class SqlitePushdownShop : PushdownShopStore
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"fdw-6969-{Guid.NewGuid():N}.db");

    /// <summary>Initializes a new instance of the <see cref="SqlitePushdownShop"/> class, the shop of data store "Shop".</summary>
    public SqlitePushdownShop()
        : base("Shop")
    {
    }

    /// <summary>Initializes a new instance of the <see cref="SqlitePushdownShop"/> class: the shop in a file of its own, under the data store name given (FDW-6970).</summary>
    /// <param name="dataStoreName">The data store name a graph's sources name it by.</param>
    public SqlitePushdownShop(string dataStoreName)
        : base(dataStoreName)
    {
    }

    /// <inheritdoc />
    public override bool Available => true;

    /// <inheritdoc />
    public override string NotAvailable => string.Empty;

    /// <inheritdoc />
    protected override string WholeNumberType => "Int64";

    /// <inheritdoc />
    protected override async Task Create(CancellationToken cancellationToken)
    {
        await using (var ado = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={_file}"))
        {
            await ado.OpenAsync(cancellationToken);
            foreach (var statement in Statements(table => $"\"{table}\"", column => $"\"{column}\"", "INTEGER", "TEXT"))
            {
                await using var command = ado.CreateCommand();
                command.CommandText = statement;
                await command.ExecuteNonQueryAsync(cancellationToken);
            }
        }
    }

    /// <inheritdoc />
    protected override Task<IDataConnection> Connect(CancellationToken cancellationToken)
    {
        var factory = new SqliteConnectionFactory(NullLogger<SqliteConnectionFactory>.Instance, NullLogger<FdwReferenceConnections.Sqlite.SqliteConnection>.Instance)
        {
            DefaultMaxParametersBeforeTempTable = 50,
        };
        var created = factory.Create(
            new SqliteConnectionConfiguration { Cache = "Default", AuthenticationType = "None", DataSource = _file, Mode = "ReadWrite", DefaultTimeout = 30 },
            resolvedSecret: null);
        created.IsSuccess.ShouldBeTrue(created.CurrentMessage);
        return Task.FromResult(created.Value.ShouldBeAssignableTo<IDataConnection>().ShouldNotBeNull());
    }

    /// <inheritdoc />
    protected override Task Drop(CancellationToken cancellationToken)
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (File.Exists(_file))
            File.Delete(_file);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    protected override IPath PathOf(string table) => new SqliteDatabasePath(table);
}
