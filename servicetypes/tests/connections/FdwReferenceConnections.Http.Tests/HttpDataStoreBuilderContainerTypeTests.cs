using System;
using System.Linq;
using System.Threading.Tasks;
using Fdw.Data.Abstractions;
using Fdw.Data.Http.Containers;
using Fdw.Services.Connections;

namespace FdwReferenceConnections.Http.Tests;

/// <summary>
/// An Http store builds Endpoint containers only, and refuses what it cannot build (FDW-6387): a container that states no type, one whose
/// type is not registered, and one typed with another connection type's option. No type is assumed for a container.
/// </summary>
public sealed class HttpDataStoreBuilderContainerTypeTests
{
    private static DataStoreImplementationConfiguration Store(string? containerTypeId) => new()
    {
        Id = Guid.NewGuid(),
        Name = "Api",
        Implementation = "Http",
        ConnectionId = Guid.NewGuid(),
        Paths =
        [
            new DataPathConfiguration
            {
                Id = Guid.NewGuid(),
                Name = "/users",
                Containers = [new DataContainerConfiguration { Id = Guid.NewGuid(), Name = "Users", TypeId = containerTypeId, Format = "Json", Fields = [] }],
            },
        ],
    };

    private static async Task<Fdw.Results.IGenericResult<IDataStore>> Build(string? containerTypeId)
    {
        var builder = new HttpDataStoreBuilder(FormatTypes.ByName("Json"));
        builder.Configure(Store(containerTypeId)).IsSuccess.ShouldBeTrue();
        return await builder.Build(TestContext.Current.CancellationToken);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task AnEndpointTypeBuildsAnEndpointContainerThatTakesItsOperationsFromTheOption()
    {
        var built = await Build("Endpoint");

        built.IsSuccess.ShouldBeTrue(built.CurrentMessage);
        var container = built.Value!.Paths.Single().Containers.Single();
        container.ContainerType.ShouldBeOfType<EndpointContainerType>();
        container.SupportedOperations.ShouldBe(container.ContainerType.SupportedOperations);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ABuildRefusesAContainerThatStatesNoTypeAndNamesIt()
    {
        var built = await Build(null);

        built.IsSuccess.ShouldBeFalse();
        built.CurrentMessage.ShouldNotBeNull().ShouldContain("Users");
        built.CurrentMessage.ShouldContain("states no container type");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ABuildRefusesAContainerWhoseTypeIsNotRegistered()
    {
        var built = await Build("NoSuchContainerType");

        built.IsSuccess.ShouldBeFalse();
        built.CurrentMessage.ShouldNotBeNull().ShouldContain("NoSuchContainerType");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ABuildRefusesAContainerTypedWithAnotherConnectionTypesOption()
    {
        // File is registered in this process (the Http options bring the Files assembly with them) and is not the Endpoint type.
        ContainerTypes.ByName("File").ShouldNotBeSameAs(ContainerTypes.NotFound);

        var built = await Build("File");

        built.IsSuccess.ShouldBeFalse();
        built.CurrentMessage.ShouldNotBeNull().ShouldContain("Users");
        built.CurrentMessage.ShouldContain("does not hold");
        built.CurrentMessage.ShouldContain("Http");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void TheHttpDataStoreTypeStatesTheContainerTypesItsBuilderBuilds()
        => new HttpDataStoreType().ContainerTypeNames.ShouldBe(["Endpoint"]);
}
