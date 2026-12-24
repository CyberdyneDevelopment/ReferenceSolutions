using System;
using System.Collections.Generic;
using System.Linq;
using Fdw.Data.Abstractions;
using Fdw.Messages;
using Fdw.Schema;
using Fdw.Services.Data.DataNodes;
using FdwReferenceSchema.Endpoints;
using Moq;
using Shouldly;
using Xunit;

namespace FdwReferenceData.Endpoints.Tests;

/// <summary>
/// The schema graph of GET /connections/{name}/schema-graph states what the catalog declares about keys (FDW-6309): the entity type, a
/// primary key's columns, every foreign key column, and one relationship for each column pair of a foreign key whose container and
/// target are both in the graph. Built from the containers a discovery returns, as the owner's console request reaches them.
/// </summary>
public sealed class GetSchemaGraphKeysTests
{
    private static readonly DiscoveredKeyMessages Messages = new(
        (key, schema, table, referencedSchema, referencedTable) => Message($"{key} -> {referencedSchema}.{referencedTable}"),
        (key, schema, table, column) => Message($"{key} {column}"));

    private static IGenericMessage Message(string text)
    {
        var message = new Mock<IGenericMessage>();
        message.Setup(m => m.Message).Returns(text);
        return message.Object;
    }

    private static Field Column(string name) => new Field
    {
        Name = name,
        FieldType = new SimpleFieldType { TypeName = "int", ClrType = typeof(int) },
        Role = DatumTypes.NotYetTyped,
    };

    private static DiscoveredContainerSpec Table(
        string schema, string name, string[] columns, string[] primaryKey, params DiscoveredForeignKeySpec[] foreignKeys)
    {
        var type = new Mock<IContainerType>();
        type.Setup(t => t.SupportedOperations).Returns(new[] { "Query", "Insert", "Update", "Delete" });
        type.Setup(t => t.Name).Returns("Table");
        var path = new Mock<IPath>();
        path.Setup(p => p.PathValue).Returns(schema);
        return new DiscoveredContainerSpec(
            name, schema, type.Object, FormatTypes.Tabular, path.Object, [.. columns.Select(Column)],
            new Dictionary<string, object>(), primaryKey, foreignKeys);
    }

    private static DiscoveredForeignKeySpec Foreign(string name, string schema, string table, params (string Column, string Referenced)[] pairs)
        => new(name, [.. pairs.Select(pair => new DiscoveredForeignKeySpecColumn(pair.Column, pair.Referenced))], schema, table);

    private static SchemaGraphResponse Graph(string? schemaFilter, params DiscoveredContainerSpec[] specs)
        => GetSchemaGraphEndpoint.ConvertToSchemaGraph(
            new GetSchemaGraphRequest { ConnectionName = "Db", SchemaFilter = schemaFilter },
            DiscoveredContainers.Assemble(specs, Messages).Value!);

    private static SchemaFieldDto Field(SchemaGraphResponse graph, string entity, string field)
        => graph.Entities.Single(e => e.FullName == entity).Fields.Single(f => f.Name == field);

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void ThePrcPriceExample_FourForeignKeyColumnsAndTheirRelationshipsAcrossSchemas()
    {
        var graph = Graph(
            null,
            Table("asset", "DeliveryZone", ["Code"], ["Code"]),
            Table("ref", "PriceType", ["Code"], ["Code"]),
            Table("ref", "MarketType", ["Code"], ["Code"]),
            Table("ref", "UnitOfMeasure", ["Code"], ["Code"]),
            Table(
                "prc",
                "Price",
                ["RowId", "DeliveryZoneCode", "PriceType", "MarketType", "UnitOfMeasureCode"],
                ["RowId"],
                Foreign("FK_Price_Zone", "asset", "DeliveryZone", ("DeliveryZoneCode", "Code")),
                Foreign("FK_Price_Type", "ref", "PriceType", ("PriceType", "Code")),
                Foreign("FK_Price_Market", "ref", "MarketType", ("MarketType", "Code")),
                Foreign("FK_Price_Uom", "ref", "UnitOfMeasure", ("UnitOfMeasureCode", "Code"))));

        Field(graph, "prc.Price", "RowId").IsPrimaryKey.ShouldBeTrue();
        Field(graph, "prc.Price", "RowId").IsForeignKey.ShouldBeFalse();
        foreach (var column in new[] { "DeliveryZoneCode", "PriceType", "MarketType", "UnitOfMeasureCode" })
            Field(graph, "prc.Price", column).IsForeignKey.ShouldBeTrue();

        graph.Entities.ShouldAllBe(entity => entity.EntityType == "Table");
        graph.Relationships.Select(r => $"{r.SourceEntity}.{r.SourceColumn}->{r.TargetEntity}.{r.TargetColumn}").ShouldBe(new[]
        {
            "prc.Price.DeliveryZoneCode->asset.DeliveryZone.Code",
            "prc.Price.PriceType->ref.PriceType.Code",
            "prc.Price.MarketType->ref.MarketType.Code",
            "prc.Price.UnitOfMeasureCode->ref.UnitOfMeasure.Code",
        });
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void EveryColumnOfACompositePrimaryKeyIsMarked()
    {
        var graph = Graph(null, Table("dbo", "OrderLine", ["OrderId", "LineNo", "Qty"], ["OrderId", "LineNo"]));

        Field(graph, "dbo.OrderLine", "OrderId").IsPrimaryKey.ShouldBeTrue();
        Field(graph, "dbo.OrderLine", "LineNo").IsPrimaryKey.ShouldBeTrue();
        Field(graph, "dbo.OrderLine", "Qty").IsPrimaryKey.ShouldBeFalse();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void ACompositeForeignKeyDrawsOneRelationshipForEachColumnPair()
    {
        var graph = Graph(
            null,
            Table("dbo", "OrderLine", ["OrderId", "LineNo"], ["OrderId", "LineNo"]),
            Table("dbo", "Shipment", ["OrderId", "LineNo"], [], Foreign("FK_Line", "dbo", "OrderLine", ("OrderId", "OrderId"), ("LineNo", "LineNo"))));

        graph.Relationships.Select(r => (r.SourceColumn, r.TargetColumn)).ShouldBe(new[] { ("OrderId", "OrderId"), ("LineNo", "LineNo") });
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void AForeignKeyColumnWhoseTargetWasNotDiscoveredIsStillMarkedAndDrawsNoRelationship()
    {
        var graph = Graph(null, Table("prc", "Price", ["RowId", "DeliveryZoneCode"], ["RowId"], Foreign("FK_Price_Zone", "asset", "DeliveryZone", ("DeliveryZoneCode", "Code"))));

        Field(graph, "prc.Price", "DeliveryZoneCode").IsForeignKey.ShouldBeTrue();
        graph.Relationships.ShouldBeEmpty();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void ASchemaFilterThatLeavesTheTargetOutDrawsNoRelationshipToIt()
    {
        var graph = Graph(
            "prc",
            Table("asset", "DeliveryZone", ["Code"], ["Code"]),
            Table("prc", "Price", ["RowId", "DeliveryZoneCode"], ["RowId"], Foreign("FK_Price_Zone", "asset", "DeliveryZone", ("DeliveryZoneCode", "Code"))));

        graph.Entities.Select(e => e.FullName).ShouldBe(new[] { "prc.Price" });
        graph.Relationships.ShouldBeEmpty();
        Field(graph, "prc.Price", "DeliveryZoneCode").IsForeignKey.ShouldBeTrue();
    }
}
