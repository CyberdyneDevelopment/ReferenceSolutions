using System.Threading;
using System.Threading.Tasks;
using Fdw.Results;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Data;
using Fdw.Services.Data.Endpoints;
using FdwReferenceDataStores.Endpoints;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceData.Endpoints.Tests;

/// <summary>
/// FDW-8797: the create route of a data store asks for a connection name of every store type but one that declares itself abstract (FDW-8723): an abstract store is
/// planned with no connection. The host's start check found the route refusing it (DATASTORE-20001) before the framework's create reached its abstract branch.
/// </summary>
public sealed class CreateDataStoreAbstractTests
{
    private sealed class Exposed()
        : CreateDataStoreEndpoint(
            new Mock<IDataStoreConfigurationProvider>(MockBehavior.Strict).Object, new Mock<IConnectionConfigurationProvider>(MockBehavior.Strict).Object,
            new Mock<ISchemaInformationService>(MockBehavior.Strict).Object, NullLogger<CreateDataStoreEndpoint>.Instance)
    {
        public Task<IGenericResult> Validate(CreateDataStoreRequest request) => ValidateCreate(request, CancellationToken.None);
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataStores.FDW8797")]
    public async Task AnAbstractStoreIsAskedForNoConnectionName()
    {
        var answer = await new Exposed().Validate(new CreateDataStoreRequest { Name = "Plan", StoreType = "Abstract" });

        answer.IsSuccess.ShouldBeTrue(answer.CurrentMessage);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("MsSql")]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataStores.FDW8797")]
    public async Task AStoreOfAnyOtherTypeWithNoConnectionNameIsStillRefused(string? storeType)
    {
        var answer = await new Exposed().Validate(new CreateDataStoreRequest { Name = "Orders", StoreType = storeType });

        answer.IsFailure.ShouldBeTrue();
        answer.CurrentMessage.ShouldNotBeNull().ShouldContain("ConnectionName is required");
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "DataStores.FDW8797")]
    public async Task AStoreThatNamesAConnectionPasses()
    {
        var answer = await new Exposed().Validate(new CreateDataStoreRequest { Name = "Orders", ConnectionName = "Main" });

        answer.IsSuccess.ShouldBeTrue(answer.CurrentMessage);
    }
}
