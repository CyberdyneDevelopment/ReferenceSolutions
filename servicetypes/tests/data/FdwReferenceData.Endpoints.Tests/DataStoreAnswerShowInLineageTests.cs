using Fdw.Services.Connections;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Data;
using Fdw.Services.Data.Endpoints;
using FdwReferenceDataStores.Endpoints;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceData.Endpoints.Tests;

/// <summary>FDW-10790: the answers of the create and update routes of a data store carry the store's ShowInLineage.</summary>
public sealed class DataStoreAnswerShowInLineageTests
{
    private sealed class ExposedCreate()
        : CreateDataStoreEndpoint(
            new Mock<IDataStoreConfigurationProvider>(MockBehavior.Strict).Object, new Mock<IConnectionConfigurationProvider>(MockBehavior.Strict).Object,
            new Mock<ISchemaInformationService>(MockBehavior.Strict).Object, NullLogger<CreateDataStoreEndpoint>.Instance)
    {
        public DataStoreDetailResponse Map(IDataStoreImplementationConfiguration saved) => MapToDetail(saved, new CreateDataStoreRequest { Name = saved.Name });
    }

    private sealed class ExposedUpdate()
        : UpdateDataStoreEndpoint(
            new Mock<IDataStoreConfigurationProvider>(MockBehavior.Strict).Object, new Mock<IConnectionConfigurationProvider>(MockBehavior.Strict).Object,
            NullLogger<UpdateDataStoreEndpoint>.Instance)
    {
        public DataStoreDetailResponse Map(IDataStoreImplementationConfiguration saved) => MapToDetail(saved, new UpdateDataStoreRequest { Name = saved.Name });
    }

    private static DataStoreImplementationConfiguration Store(bool shown)
        => new() { Name = "Orders", Implementation = "MsSql", ShowInLineage = shown };

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheAnswerOfACreateCarriesIt(bool shown) => new ExposedCreate().Map(Store(shown)).ShowInLineage.ShouldBe(shown);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheAnswerOfAnUpdateCarriesIt(bool shown) => new ExposedUpdate().Map(Store(shown)).ShowInLineage.ShouldBe(shown);
}
