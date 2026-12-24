using System;
using System.Linq;
using System.Threading.Tasks;
using Fdw.Data.Abstractions;
using Fdw.Data.MsSql;
using Fdw.Services.Connections;

namespace FdwReferenceConnections.MsSql.Tests;

/// <summary>
/// An SQL Server store builds the container class its container's type option names, and refuses what it cannot build (FDW-6387): a
/// container that states no type, one whose type is not registered, and one typed with another connection type's option. A
/// StoredProcedure is built into its own container class, which states Execute only (FDW-6682). A container is never read as a table by default.
/// </summary>
public sealed class MsSqlDataStoreBuilderContainerTypeTests
{
    private static DataStoreImplementationConfiguration Store(string? containerTypeId) => new()
    {
        Id = Guid.NewGuid(),
        Name = "Sql",
        Implementation = "MsSql",
        ConnectionId = Guid.NewGuid(),
        Paths =
        [
            new DataPathConfiguration
            {
                Id = Guid.NewGuid(),
                Name = "dbo",
                Containers =
                [
                    new DataContainerConfiguration { Id = Guid.NewGuid(), Name = "Customers", TypeId = containerTypeId, Fields = [] },
                ],
            },
        ],
    };

    private static async Task<Fdw.Results.IGenericResult<IDataStore>> Build(string? containerTypeId)
    {
        var builder = new MsSqlDataStoreBuilder();
        builder.Configure(Store(containerTypeId)).IsSuccess.ShouldBeTrue();
        return await builder.Build(TestContext.Current.CancellationToken);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ATableTypeBuildsATableContainerWithFullOperations()
    {
        var built = await Build("Table");

        built.IsSuccess.ShouldBeTrue(built.CurrentMessage);
        var container = built.Value!.Paths.Single().Containers.Single();
        container.ShouldBeOfType<MsSqlTableContainer>();
        container.SupportedOperations.ShouldBe(new[] { "Query", "Insert", "Update", "Delete" });
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task AViewTypeBuildsAViewContainerThatOnlyQueries()
    {
        var built = await Build("View");

        built.IsSuccess.ShouldBeTrue(built.CurrentMessage);
        var container = built.Value!.Paths.Single().Containers.Single();
        container.ShouldBeOfType<MsSqlViewContainer>();
        container.SupportedOperations.ShouldBe(new[] { "Query" });
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task AContainerThatStatesNoTypeIsRefusedNotReadAsATable()
    {
        var built = await Build(null);

        built.IsSuccess.ShouldBeFalse();
        built.CurrentMessage.ShouldNotBeNull().ShouldContain("Customers");
        built.CurrentMessage.ShouldContain("states no container type");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ATypeThatIsNotRegisteredIsRefusedNotReadAsATable()
    {
        var built = await Build("MsSqlView");

        built.IsSuccess.ShouldBeFalse();
        built.CurrentMessage.ShouldNotBeNull().ShouldContain("MsSqlView");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ATypeThatIsAnotherConnectionTypesOptionIsRefused()
    {
        // PostgreSqlTable is registered in this process (the test project references the PostgreSql options); it is not SQL Server's.
        ContainerTypes.ByName("PostgreSqlTable").ShouldNotBeSameAs(ContainerTypes.NotFound);

        var built = await Build("PostgreSqlTable");

        built.IsSuccess.ShouldBeFalse();
        built.CurrentMessage.ShouldNotBeNull().ShouldContain("Customers");
        built.CurrentMessage.ShouldContain("PostgreSqlTable");
        built.CurrentMessage.ShouldContain("does not hold");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task AStoredProcedureTypeBuildsAStoredProcedureContainerThatOnlyExecutes()
    {
        var built = await Build("StoredProcedure");

        built.IsSuccess.ShouldBeTrue(built.CurrentMessage);
        var container = built.Value!.Paths.Single().Containers.Single();
        container.ShouldBeOfType<MsSqlStoredProcedureContainer>();
        container.SupportedOperations.ShouldBe(new[] { "Execute" });
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void TheMsSqlDataStoreTypeStatesTheContainerTypesItsBuilderBuilds()
        => new MsSqlDataStoreType().ContainerTypeNames.ShouldBe(["Table", "View", "StoredProcedure"]);
}
