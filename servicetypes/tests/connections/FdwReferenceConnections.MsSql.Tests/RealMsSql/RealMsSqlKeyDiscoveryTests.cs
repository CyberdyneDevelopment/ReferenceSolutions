using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Fdw.Data.Abstractions;
using Fdw.Messages;
using Fdw.Results;
using FdwReferenceConnections.MsSql.Discovery;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.MsSql.Tests.RealMsSql;

/// <summary>
/// The keys a SQL Server discovery reads off a real catalog reach the containers it returns (FDW-6309): primary keys, composite ones in
/// key order, foreign keys within a schema and across schemas, a foreign key whose target the discovery did not include, and a login that
/// cannot see the metadata. They skip, visibly, unless <c>FDW_TEST_MSSQL_CONNECTION</c> names a server.
/// </summary>
[Collection(nameof(RealMsSqlScratchCollection))]
public sealed class RealMsSqlKeyDiscoveryTests(RealMsSqlKeysFixture fixture) : IClassFixture<RealMsSqlKeysFixture>
{
    private static async Task<IGenericResult<IReadOnlyList<IStorageContainer>>> Discover(
        MsSqlConnection connection, params string[] schemas)
    {
        var read = await new MsSqlSchemaDiscoverer(NullLogger<MsSqlSchemaDiscoverer>.Instance)
            .DiscoverSchema(connection, RealMsSqlKeysFixture.Options(schemas), TestContext.Current.CancellationToken);
        // The conversion the connection type applies to what the discoverer read, so the tests read the containers a host gets.
        return MsSqlConnectionType.ContainersOf(NullLogger.Instance, "RealMsSql", read);
    }

    private static IStorageContainer Table(IGenericResult<IReadOnlyList<IStorageContainer>> discovery, string schema, string name)
        => discovery.Value!.Single(container =>
            string.Equals(container.Name, name, StringComparison.Ordinal)
            && string.Equals((string)container.Metadata["SchemaName"], schema, StringComparison.Ordinal));

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task APrimaryKeyIsReadAndACompositeOneIsReadWholeInKeyOrderNotColumnOrder()
    {
        fixture.RequireDatabase();

        var discovery = await Discover(fixture.Connect(), fixture.Sales, fixture.Reference);

        discovery.IsSuccess.ShouldBeTrue(discovery.CurrentMessage);
        Table(discovery, fixture.Sales, "Customer").PrimaryKeyFieldNames().ShouldBe(new[] { "Id" });
        Table(discovery, fixture.Reference, "Zone").PrimaryKeyFieldNames().ShouldBe(new[] { "Code" });
        // The table lists OrderId first and its primary key LineNo first.
        Table(discovery, fixture.Sales, "OrderLine").PrimaryKeyFieldNames().ShouldBe(new[] { "LineNo", "OrderId" });
        Table(discovery, fixture.Sales, "Journal").Keys.ShouldBeEmpty();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task AForeignKeyWithinASchemaAndACompositeOneAreReadAndResolvedToTheirTargets()
    {
        fixture.RequireDatabase();

        var discovery = await Discover(fixture.Connect(), fixture.Sales, fixture.Reference);

        discovery.IsSuccess.ShouldBeTrue(discovery.CurrentMessage);
        var shipment = Table(discovery, fixture.Sales, "Shipment");
        shipment.ForeignKeyFieldNames().ShouldBe(new[] { "CustomerId", "OrderId", "LineNo" }, ignoreOrder: true);
        var pairs = shipment.ForeignKeyColumnPairs();
        pairs.Where(pair => pair.KeyName == "FK_Shipment_Customer")
            .Select(pair => (pair.Column, pair.ReferencedContainer.Name, pair.ReferencedColumn))
            .ShouldBe(new[] { ("CustomerId", "Customer", "Id") });
        pairs.Where(pair => pair.KeyName == "FK_Shipment_Line")
            .Select(pair => (pair.Column, pair.ReferencedContainer.Name, pair.ReferencedColumn))
            .ShouldBe(new[] { ("OrderId", "OrderLine", "OrderId"), ("LineNo", "OrderLine", "LineNo") }, ignoreOrder: true);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task AForeignKeyAcrossSchemasIsResolvedWhenBothSchemasAreIncluded()
    {
        fixture.RequireDatabase();

        var discovery = await Discover(fixture.Connect(), fixture.Sales, fixture.Reference);

        var pair = Table(discovery, fixture.Sales, "Price").ForeignKeyColumnPairs().Single();
        pair.KeyName.ShouldBe("FK_Price_Zone");
        pair.Column.ShouldBe("ZoneCode");
        pair.ReferencedContainer.Name.ShouldBe("Zone");
        pair.ReferencedColumn.ShouldBe("Code");
        discovery.Messages.ShouldBeEmpty();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task AForeignKeyWhoseTargetSchemaIsNotIncludedIsStillAForeignKeyColumnDrawsNoRelationshipAndIsSaidOnce()
    {
        fixture.RequireDatabase();

        var discovery = await Discover(fixture.Connect(), fixture.Sales);

        discovery.IsSuccess.ShouldBeTrue(discovery.CurrentMessage);
        var price = Table(discovery, fixture.Sales, "Price");
        price.ForeignKeyFieldNames().ShouldBe(new[] { "ZoneCode" });
        price.ForeignKeyColumnPairs().ShouldBeEmpty();
        var warning = discovery.Messages.Single(message => (message.Message ?? string.Empty).Contains("FK_Price_Zone", StringComparison.Ordinal));
        warning.Code.ShouldNotBeNullOrEmpty();
        warning.Message.ShouldContain($"{fixture.Reference}.Zone");
        warning.Message.ShouldContain($"{fixture.Sales}.Price");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task ALoginThatCannotSeeAKeyIsToldSoByTableNeverAsATableWithNone()
    {
        fixture.RequireDatabase();
        var admin = await Discover(fixture.Connect(), fixture.Sales, fixture.Reference);
        admin.IsSuccess.ShouldBeTrue(admin.CurrentMessage);

        // A login that may read the rows of both schemas and nothing else, so no VIEW DEFINITION.
        try
        {
            await fixture.Exec($"CREATE LOGIN [{fixture.RestrictedLogin}] WITH PASSWORD = N'{fixture.RestrictedPassword}', CHECK_POLICY = OFF");
            await fixture.Exec($"CREATE USER [{fixture.RestrictedLogin}] FOR LOGIN [{fixture.RestrictedLogin}]");
        }
        catch (Microsoft.Data.SqlClient.SqlException ex)
        {
            Assert.Skip($"The configured login may not create a login and a user, so a login without the metadata permission cannot be made here: {ex.Message}");
        }

        await fixture.Exec($"GRANT SELECT ON SCHEMA::[{fixture.Sales}] TO [{fixture.RestrictedLogin}]");
        await fixture.Exec($"GRANT SELECT ON SCHEMA::[{fixture.Reference}] TO [{fixture.RestrictedLogin}]");

        var restricted = await Discover(fixture.ConnectRestricted(), fixture.Sales, fixture.Reference);

        // Either the login reads the key, or the discovery says, by table, that it could not: never a table that has a key,
        // reads as one with none and carries no word about it.
        restricted.IsSuccess.ShouldBeTrue(restricted.CurrentMessage);
        foreach (var seen in restricted.Value!)
        {
            var schema = (string)seen.Metadata["SchemaName"];
            var truth = Table(admin, schema, seen.Name);
            var lostPrimaryKey = truth.PrimaryKeyFieldNames().Count > 0 && seen.PrimaryKeyFieldNames().Count == 0;
            var lostForeignKey = truth.ForeignKeyFieldNames().Count > 0 && seen.ForeignKeyFieldNames().Count == 0;
            if (lostPrimaryKey || lostForeignKey)
            {
                restricted.Messages
                    .Any(message => (message.Message ?? string.Empty).Contains($"{schema}.{seen.Name}", StringComparison.Ordinal))
                    .ShouldBeTrue($"{schema}.{seen.Name} lost a key the catalog declares and the discovery did not say so");
            }
        }

        restricted.Messages.ShouldAllBe(message => !string.IsNullOrEmpty(message.Code));
    }
}
