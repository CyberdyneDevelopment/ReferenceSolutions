using System.Collections.Generic;
using System.Linq;
using Fdw.Data.MsSql;
using Fdw.Configuration.Persistence.Schema;
using Fdw.Services.Connections.MsSql.Discovery;
using Fdw.Services.Data.DataNodes;
using FdwReferenceConnections.MsSql.Discovery;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.MsSql.Tests.Discovery;

/// <summary>
/// What the MsSql discoverer reads of a table's keys reaches the container a discovery returns (FDW-6309): the primary key whole, the
/// foreign keys with their column pairs in key order, and the target of each resolved among the containers of the discovery.
/// </summary>
public sealed class MsSqlSchemaConversionKeysTests
{
    private static DiscoveredField Column(string name, int ordinal, bool primaryKey = false) => new()
    {
        Name = name,
        SqlType = "int",
        IsNullable = false,
        Ordinal = ordinal,
        IsPrimaryKey = primaryKey,
    };

    private static DiscoveredContainerSpec Spec(string schema, DiscoveredContainer discovered)
    {
        var spec = MsSqlSchemaConversion.ToSpec(NullLogger.Instance, schema, discovered);
        spec.IsSuccess.ShouldBeTrue(spec.CurrentMessage);
        return spec.Value!;
    }

    private static DiscoveredContainer Price() => new()
    {
        Name = "Price",
        ContainerType = "Table",
        SchemaName = "prc",
        Fields = [Column("RowId", 1, primaryKey: true), Column("DeliveryZoneCode", 2), Column("PriceType", 3)],
        PrimaryKeyColumns = ["RowId"],
        Indexes = [],
        ForeignKeys =
        [
            new DiscoveredForeignKey
            {
                Name = "FK_Price_Zone",
                Columns = [new DiscoveredForeignKeyColumn { ColumnName = "DeliveryZoneCode", ReferencedColumnName = "Code", Ordinal = 1 }],
                ReferencedSchema = "asset",
                ReferencedTable = "DeliveryZone",
                OnDelete = new NoActionForeignKeyAction(),
                OnUpdate = new NoActionForeignKeyAction(),
            },
        ],
    };

    private static DiscoveredContainer DeliveryZone() => new()
    {
        Name = "DeliveryZone",
        ContainerType = "Table",
        SchemaName = "asset",
        Fields = [Column("Code", 1, primaryKey: true)],
        PrimaryKeyColumns = ["Code"],
        Indexes = [],
    };

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void TheSpecCarriesThePrimaryKeyAndTheForeignKeyWithItsColumnPairs()
    {
        var spec = Spec("prc", Price());

        spec.SchemaName.ShouldBe("prc");
        spec.Path.PathValue.ShouldBe("prc");
        spec.PrimaryKeyColumns.ShouldBe(new[] { "RowId" });
        var foreign = spec.ForeignKeys.Single();
        foreign.Name.ShouldBe("FK_Price_Zone");
        foreign.ReferencedSchema.ShouldBe("asset");
        foreign.ReferencedTable.ShouldBe("DeliveryZone");
        foreign.Columns.Select(pair => (pair.Column, pair.ReferencedColumn)).ShouldBe(new[] { ("DeliveryZoneCode", "Code") });
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void AssembledAcrossSchemasTheForeignKeyIsResolvedToItsTarget()
    {
        var assembled = DiscoveredContainers.Assemble(
            [Spec("prc", Price()), Spec("asset", DeliveryZone())],
            new DiscoveredKeyMessages(
                (key, schema, table, referencedSchema, referencedTable) => throw new System.InvalidOperationException("the target is in the discovery"),
                (key, schema, table, column) => throw new System.InvalidOperationException("no column is missing")));

        assembled.IsSuccess.ShouldBeTrue(assembled.CurrentMessage);
        var price = assembled.Value!.Single(container => container.Name == "Price");
        price.Keys.Single(key => key.KeyType.Name == "Foreign").ReferencedContainer!.Name.ShouldBe("DeliveryZone");
        price.Keys.Single(key => key.KeyType.Name == "PrimaryKey").KeyFields.Single().LocalField.Name.ShouldBe("RowId");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void ATableAndAViewAreTheirOwnOptionsAndTakeTheirOperationsFromThem()
    {
        var table = Spec("prc", Price());
        var view = Spec("prc", new DiscoveredContainer { Name = "v", ContainerType = "View", SchemaName = "prc", Fields = [], PrimaryKeyColumns = [], Indexes = [] });

        table.ContainerType.ShouldBeOfType<TableContainerType>();
        view.ContainerType.ShouldBeOfType<ViewContainerType>();
        table.ContainerType.SupportedOperations.ShouldBe(new[] { "Query", "Insert", "Update", "Delete" });
        view.ContainerType.SupportedOperations.ShouldBe(new[] { "Query" });
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void AContainerTypeWordTheSqlServerDiscovererDoesNotWriteIsRefusedWithACodedMessage()
    {
        var refused = MsSqlSchemaConversion.ToSpec(
            NullLogger.Instance,
            "prc",
            new DiscoveredContainer { Name = "m", ContainerType = "MaterializedView", SchemaName = "prc", Fields = [], PrimaryKeyColumns = [], Indexes = [] });

        refused.IsSuccess.ShouldBeFalse();
        refused.CurrentMessage.ShouldNotBeNull().ShouldContain("MaterializedView");
    }
}
