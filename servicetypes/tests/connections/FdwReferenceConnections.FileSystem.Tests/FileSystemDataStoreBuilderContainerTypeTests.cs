using System;
using System.Linq;
using System.Threading.Tasks;
using Fdw.Data.Abstractions;
using Fdw.Data.Files.Containers;
using Fdw.Services.Connections;

namespace FdwReferenceConnections.FileSystem.Tests;

/// <summary>
/// A file store's containers are typed with this connection type's own File option, take their operations from it, and a container type
/// ContainerTypes does not hold refuses the build instead of typing the container with the NotFound placeholder (FDW-6309, FDW-6387).
/// </summary>
public sealed class FileSystemDataStoreBuilderContainerTypeTests
{
    private static DataStoreImplementationConfiguration Store(string? containerTypeId) => new()
    {
        Id = Guid.NewGuid(),
        Name = "Files",
        Implementation = "FileSystem",
        ConnectionId = Guid.NewGuid(),
        Paths =
        [
            new DataPathConfiguration
            {
                Id = Guid.NewGuid(),
                Name = "inbox",
                Containers =
                [
                    new DataContainerConfiguration
                    {
                        Id = Guid.NewGuid(),
                        Name = "orders",
                        Format = "Json",
                        TypeId = containerTypeId,
                        Fields = [],
                    },
                ],
            },
        ],
    };

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task AContainerThatStatesTheFileTypeIsTheFileOptionAndTakesItsOperationsFromIt()
    {
        var builder = new FileSystemDataStoreBuilder(FormatTypes.ByName("Json"));
        builder.Configure(Store(containerTypeId: "File")).IsSuccess.ShouldBeTrue();

        var built = await builder.Build(TestContext.Current.CancellationToken);

        built.IsSuccess.ShouldBeTrue(built.CurrentMessage);
        var container = built.Value!.Paths.Single().Containers.Single();
        container.ContainerType.ShouldBeOfType<FileContainerType>();
        container.SupportedOperations.ShouldBe(container.ContainerType.SupportedOperations);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ABuildRefusesAContainerThatStatesNoTypeAndNamesIt()
    {
        var builder = new FileSystemDataStoreBuilder(FormatTypes.ByName("Json"));
        builder.Configure(Store(containerTypeId: null)).IsSuccess.ShouldBeTrue();

        var built = await builder.Build(TestContext.Current.CancellationToken);

        built.IsSuccess.ShouldBeFalse();
        built.CurrentMessage.ShouldNotBeNull().ShouldContain("orders");
        built.CurrentMessage.ShouldContain("states no container type");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ABuildRefusesAContainerTypedWithAnotherConnectionTypesOption()
    {
        // Table is SQL Server's option, registered in this process (the test project references the SQL Server options); it is not File.
        ContainerTypes.ByName("Table").ShouldNotBeSameAs(ContainerTypes.NotFound);
        var builder = new FileSystemDataStoreBuilder(FormatTypes.ByName("Json"));
        builder.Configure(Store("Table")).IsSuccess.ShouldBeTrue();

        var built = await builder.Build(TestContext.Current.CancellationToken);

        built.IsSuccess.ShouldBeFalse();
        built.CurrentMessage.ShouldNotBeNull().ShouldContain("orders");
        built.CurrentMessage.ShouldContain("Table");
        built.CurrentMessage.ShouldContain("does not hold");
        built.CurrentMessage.ShouldContain("FileSystem");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public async Task ABuildRefusesAContainerWhoseTypeIsNotRegisteredAndNamesBoth()
    {
        var builder = new FileSystemDataStoreBuilder(FormatTypes.ByName("Json"));
        builder.Configure(Store("NoSuchContainerType")).IsSuccess.ShouldBeTrue();

        var built = await builder.Build(TestContext.Current.CancellationToken);

        built.IsSuccess.ShouldBeFalse();
        built.CurrentMessage.ShouldNotBeNull().ShouldContain("orders");
        built.CurrentMessage.ShouldContain("NoSuchContainerType");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataIntegrity")]
    public void TheFileSystemDataStoreTypeStatesTheContainerTypesItsBuilderBuilds()
        => new FileSystemDataStoreType().ContainerTypeNames.ShouldBe(["File"]);
}
