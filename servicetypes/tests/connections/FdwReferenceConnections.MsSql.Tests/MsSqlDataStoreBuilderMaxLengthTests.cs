using System;
using System.Linq;
using System.Threading.Tasks;
using Fdw.Data.Abstractions;

namespace FdwReferenceConnections.MsSql.Tests;

/// <summary>
/// The maximum length a container declaration states for a field reaches the SQL Server container's schema (FDW-6585).
/// </summary>
/// <remarks>
/// Why this exists: FDW-6581 made the generic builder carry a declared length, but a SQL Server store, which is what ConfigurationDb is on every host, is built by this builder,
/// which passed no length and so left the limits of the data option rules (FDW-6575) empty on a real host. The container is built by the real builder.
/// </remarks>
public sealed class MsSqlDataStoreBuilderMaxLengthTests
{
    private static async Task<IDataContainer> Build(params DataContainerFieldConfiguration[] fields)
    {
        var store = new DataStoreImplementationConfiguration
        {
            Id = Guid.NewGuid(),
            Name = "ConfigurationDb",
            Implementation = "MsSql",
            ConnectionId = Guid.NewGuid(),
            Paths =
            [
                new DataPathConfiguration
                {
                    Id = Guid.NewGuid(),
                    Name = "data",
                    Containers = [new DataContainerConfiguration { Id = Guid.NewGuid(), Name = "DataConfigurationRule", TypeId = "Table", Fields = [.. fields] }],
                },
            ],
        };

        var builder = new MsSqlDataStoreBuilder();
        builder.Configure(store).IsSuccess.ShouldBeTrue();
        var built = await builder.Build(TestContext.Current.CancellationToken);
        built.IsSuccess.ShouldBeTrue(built.CurrentMessage);
        return built.Value!.Paths.Single().Containers.Single();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public async Task ADeclaredMaxLengthIsReadBackFromTheBuiltContainersSchemaUnderTheMaxLengthKey()
    {
        var container = await Build(new DataContainerFieldConfiguration { Id = Guid.NewGuid(), Name = "Name", Ordinal = 0, DataType = "varchar", MaxLength = 200 });

        container.Schema.Fields.Single().Metadata.ShouldNotBeNull()["MaxLength"].ShouldBe(200);
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public async Task AFieldThatDeclaresNoMaxLengthHasNoMaxLengthEntry()
    {
        var container = await Build(new DataContainerFieldConfiguration { Id = Guid.NewGuid(), Name = "Description", Ordinal = 0, DataType = "varchar" });

        container.Schema.Fields.Single().Metadata.ShouldBeNull();
    }
}
