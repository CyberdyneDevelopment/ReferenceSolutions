using System;
using System.Threading;
using System.Threading.Tasks;
using FastEndpoints;
using Fdw.Results;
using Fdw.Services.Connections;
using Fdw.Services.Data;
using Fdw.Services.Multitenancy.Abstractions.Logging;
using FdwReferenceDataStores.Endpoints;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceData.Endpoints.Tests;

/// <summary>
/// FDW-5598: adding a path to a data store the caller's tenant may not change answers the refusal and nothing about the store: its paths are not read, so a caller
/// cannot ask which path names it already has.
/// </summary>
[Collection(nameof(FastEndpointsHostCollection))]
public sealed class AddDataStorePathTenantGateTests() : FastEndpointsUnitTests(typeof(AddDataStorePathEndpoint))
{
    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Security")]
    public async Task AddingAPathToAnotherTenantsStoreAnswers403BeforeItsPathsAreRead()
    {
        var storeId = Guid.CreateVersion7();
        var store = new Mock<IDataStoreImplementationConfiguration>(MockBehavior.Strict);
        store.SetupGet(s => s.Id).Returns(storeId);
        var stores = new Mock<IDataStoreConfigurationProvider>(MockBehavior.Strict);
        stores.Setup(s => s.Get("Crm", It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IDataStoreImplementationConfiguration>.Success(store.Object));
        stores.Setup(s => s.PermitWrite(storeId, It.IsAny<CancellationToken>())).ReturnsAsync(GenericResult.Failure(
            CrossTenantChangeLog.Refused(NullLogger.Instance, "CrossTenantDataStoreWrite", Guid.CreateVersion7(), Guid.CreateVersion7())));
        var writes = new Mock<IDataStoreWrites>(MockBehavior.Strict);
        var endpoint = Factory.Create<AddDataStorePathEndpoint>(stores.Object, writes.Object, NullLogger<AddDataStorePathEndpoint>.Instance);

        await endpoint.HandleAsync(new AddDataStorePathRequest { Name = "Crm", PathName = "dbo" }, TestContext.Current.CancellationToken);

        endpoint.HttpContext.Response.StatusCode.ShouldBe(403);
        writes.Invocations.ShouldBeEmpty();
    }
}
