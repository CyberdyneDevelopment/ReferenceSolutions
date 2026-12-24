using System.Linq;
using Fdw.Data.PostgreSql;
using Fdw.Services.Connections.PostgreSql.Discovery;
using Fdw.Services.Data.DataNodes;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.PostgreSql.Tests;

/// <summary>
/// What the PostgreSQL discoverer reads of a table's keys reaches the container a discovery returns (FDW-6309): the primary key whole,
/// each foreign key with its column pairs in key order, and the target of each resolved among the containers of the discovery.
/// </summary>
public sealed class PostgreSqlDiscoveredSpecsTests
{
    private static DiscoveredField Column(string name, int ordinal, bool primaryKey = false) => new()
    {
        Name = name,
        SqlType = "integer",
        IsNullable = false,
        Ordinal = ordinal,
        IsPrimaryKey = primaryKey,
    };

    private static DiscoveredContainerSpec Spec(string schema, DiscoveredContainer discovered)
    {
        var spec = PostgreSqlDiscoveredSpecs.ToSpec(NullLogger.Instance, schema, discovered);
        spec.IsSuccess.ShouldBeTrue(spec.CurrentMessage);
        return spec.Value!;
    }

    private static DiscoveredContainer Line() => new()
    {
        Name = "order_line",
        ContainerType = "Table",
        Fields = [Column("order_id", 1, primaryKey: true), Column("line_no", 2, primaryKey: true), Column("qty", 3)],
        PrimaryKeyColumns = ["order_id", "line_no"],
        Indexes = [],
    };

    private static DiscoveredContainer Shipment() => new()
    {
        Name = "shipment",
        ContainerType = "Table",
        Fields = [Column("id", 1, primaryKey: true), Column("order_id", 2), Column("line_no", 3)],
        PrimaryKeyColumns = ["id"],
        Indexes = [],
        ForeignKeys =
        [
            new DiscoveredForeignKey
            {
                Name = "fk_shipment_line",
                ReferencedSchema = "sales",
                ReferencedTable = "order_line",
                Columns =
                [
                    new DiscoveredForeignKeyColumn { ColumnName = "line_no", ReferencedColumnName = "line_no", Ordinal = 2 },
                    new DiscoveredForeignKeyColumn { ColumnName = "order_id", ReferencedColumnName = "order_id", Ordinal = 1 },
                ],
            },
        ],
    };

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void TheSpecCarriesTheWholePrimaryKeyAndTheForeignKeyColumnPairsInKeyOrder()
    {
        var spec = Spec("sales", Shipment());

        spec.PrimaryKeyColumns.ShouldBe(new[] { "id" });
        var foreign = spec.ForeignKeys.Single();
        foreign.Name.ShouldBe("fk_shipment_line");
        foreign.ReferencedSchema.ShouldBe("sales");
        foreign.ReferencedTable.ShouldBe("order_line");
        foreign.Columns.Select(pair => (pair.Column, pair.ReferencedColumn)).ShouldBe(new[] { ("order_id", "order_id"), ("line_no", "line_no") });
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void AssembledTheCompositeForeignKeyIsResolvedToItsTargetAndTheTargetKeepsItsWholeKey()
    {
        var assembled = DiscoveredContainers.Assemble(
            [Spec("sales", Line()), Spec("sales", Shipment())],
            new DiscoveredKeyMessages(
                (key, schema, table, referencedSchema, referencedTable) => throw new System.InvalidOperationException("the target is in the discovery"),
                (key, schema, table, column) => throw new System.InvalidOperationException("no column is missing")));

        assembled.IsSuccess.ShouldBeTrue(assembled.CurrentMessage);
        var line = assembled.Value!.Single(container => container.Name == "order_line");
        line.Keys.Single(key => key.KeyType.Name == "PrimaryKey").KeyFields.Select(field => field.LocalField.Name).ShouldBe(new[] { "order_id", "line_no" });
        var shipment = assembled.Value!.Single(container => container.Name == "shipment");
        var foreign = shipment.Keys.Single(key => key.KeyType.Name == "Foreign");
        foreign.ReferencedContainer!.Name.ShouldBe("order_line");
        foreign.KeyFields.Select(field => (field.LocalField.Name, field.ReferencedField!.Name)).ShouldBe(new[] { ("order_id", "order_id"), ("line_no", "line_no") });
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void ATableIsThePostgreSqlTableOptionAndAViewThePostgreSqlViewOptionAndEachStatesItsOperations()
    {
        var table = Spec("sales", Line());
        var view = Spec("sales", new DiscoveredContainer
        {
            Name = "v_orders",
            ContainerType = "View",
            Fields = [Column("id", 1)],
            PrimaryKeyColumns = [],
            Indexes = [],
        });

        // This process is PostgreSQL-only: the options are PostgreSQL's own, never the SQL Server names Table and View, which are the
        // NotFound placeholder here (FDW-6309, FDW-6387).
        table.ContainerType.ShouldBeOfType<PostgreSqlTableContainerType>();
        view.ContainerType.ShouldBeOfType<PostgreSqlViewContainerType>();
        table.ContainerType.SupportedOperations.ShouldBe(new[] { "Query", "Insert", "Update", "Delete" });
        view.ContainerType.SupportedOperations.ShouldBe(new[] { "Query" });
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void AContainerTypeWordThePostgreSqlDiscovererDoesNotWriteIsRefusedWithACodedMessage()
    {
        var refused = PostgreSqlDiscoveredSpecs.ToSpec(
            NullLogger.Instance,
            "sales",
            new DiscoveredContainer { Name = "p", ContainerType = "StoredProcedure", Fields = [], PrimaryKeyColumns = [], Indexes = [] });

        refused.IsSuccess.ShouldBeFalse();
        refused.CurrentMessage.ShouldNotBeNull().ShouldContain("StoredProcedure");
    }
}
