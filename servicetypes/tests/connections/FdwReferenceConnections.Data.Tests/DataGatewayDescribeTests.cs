using Fdw.Data.Abstractions;
using Fdw.Data.DataSets.Abstractions;
using Fdw.Messages;
using Fdw.Results;
using Fdw.Services.Abstractions;
using Fdw.Services.Connections.Abstractions;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Data.Limits;
using Fdw.Services.Data.Results;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fdw.Services.Data.Tests;

/// <summary>
/// FDW-7367: <c>DataGatewayService.Describe</c>, the pushdown offer, reads the data store's row with <c>Get(store, RecordOnly, WithoutFilledMembers)</c> (FDW-7340). The planner
/// tests mock <c>IDataGateway.Describe</c>, so the real method was never run. Here the store provider is STRICT and answers only that lean read: a read that states anything
/// else, or nothing, throws, so a call that fell back to the whole read fails the test.
/// </summary>
[Collection(nameof(DataServiceTestCollection))]
public sealed class DataGatewayDescribeTests
{
    private const string Store = "Shop";
    private const string Path = "dbo";
    private const string Container = "Orders";

    private readonly Mock<IDataConnectionProvider> _connections = new();
    private readonly Mock<IDataSetConfigurationProvider> _dataSets = new();
    private readonly Mock<IDomainConfigurationProvider<IDataStoreImplementationConfiguration>> _storeRows = new(MockBehavior.Strict);
    private readonly Mock<IDataStoreProvider> _stores = new();
    private readonly Mock<IConnectionLimitResolver> _limits = new();
    private readonly Guid _storeId = Guid.NewGuid();
    private readonly Guid _connectionId = Guid.NewGuid();

    public DataGatewayDescribeTests()
    {
        _limits.Setup(r => r.Resolve(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(GenericResult<IReadOnlyList<ConnectionLimitConfiguration>>.Success((IReadOnlyList<ConnectionLimitConfiguration>)[]));
    }

    private DataGatewayService Gateway()
        => new(NullLoggerFactory.Instance, _connections.Object, Mock.Of<IPlatformConnectionProvider>(), _dataSets.Object, _storeRows.Object, _limits.Object,
            new ConnectionLimitCounterStore(), TestFieldTransformations.NoAttachments(),
            dataStoreProvider: _stores.Object);

    private IDataStoreImplementationConfiguration Row() => new DataStoreImplementationConfiguration { Id = _storeId, Name = Store, ConnectionId = _connectionId };

    private void StoreExists(bool declaredByHost)
        => _stores.Setup(p => p.GetReference(Store, It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<DataStoreReference>.Success(new DataStoreReference(Store, _connectionId, declaredByHost)));

    private void ContainerAndConnectionResolve(bool joinsInStore)
    {
        var schema = new Mock<IContainerSchema>();
        schema.Setup(s => s.GetReturnedFields(It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<bool>(), It.IsAny<bool>())).Returns((IReadOnlyList<IField>)Array.Empty<IField>());
        var container = new Mock<IDataContainer>();
        container.Setup(c => c.Name).Returns(Container);
        container.Setup(c => c.Schema).Returns(schema.Object);
        container.Setup(c => c.Keys).Returns((IReadOnlyList<IContainerKey>)Array.Empty<IContainerKey>());
        container.Setup(c => c.Nodes).Returns((IReadOnlyList<IDataNode>)Array.Empty<IDataNode>());
        container.Setup(c => c.Description).Returns((string?)null);
        _stores.Setup(p => p.Get(Store, Path, Container, It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IDataContainer>.Success(container.Object));

        var connection = new Mock<IDataConnection>();
        connection.Setup(c => c.JoinsInStore).Returns(joinsInStore);
        _connections.Setup(p => p.Get(_connectionId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IDataConnection>.Success(connection.Object));
    }

    private void LeanRead(Func<IGenericResult<IDataStoreImplementationConfiguration>> answer)
        => _storeRows.Setup(s => s.Get(Store, ConfigurationLevels.RecordOnly, It.Is<ConfigurationReadOptions>(o => !o.FillsMembers), It.IsAny<CancellationToken>()))
            .ReturnsAsync(answer);

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "FDW-7367")]
    public async Task AStoreTheHostDoesNotDeclareIsDescribedFromItsRowReadWithoutTheFilledMembers()
    {
        StoreExists(declaredByHost: false);
        ContainerAndConnectionResolve(joinsInStore: true);
        LeanRead(() => GenericResult<IDataStoreImplementationConfiguration>.Success(Row()));

        var described = await Gateway().Describe(new DataStoreTarget(Store, Path, Container), TestContext.Current.CancellationToken);

        described.IsSuccess.ShouldBeTrue(described.CurrentMessage);
        described.Value!.DataStoreId.ShouldBe(_storeId);
        described.Value.JoinsInStore.ShouldBeTrue();
        described.Value.Returned.ShouldBeEmpty();
        described.Value.PrimaryKey.ShouldBeEmpty();
        // Why at least twice: resolving the connection reads the store's ConnectionId (DataGatewayService.cs:422) and the offer reads the record Id (:540); both state the lean read.
        _storeRows.Verify(s => s.Get(Store, ConfigurationLevels.RecordOnly, It.Is<ConfigurationReadOptions>(o => !o.FillsMembers), It.IsAny<CancellationToken>()), Times.AtLeast(2));
        _storeRows.VerifyNoOtherCalls();
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "FDW-7367")]
    public async Task AStoreRowThatIsGoneWhenTheOfferReadsItIsNotOffered()
    {
        StoreExists(declaredByHost: false);
        ContainerAndConnectionResolve(joinsInStore: false);
        // Why a sequence: the connection resolution reads the row first (it carries the ConnectionId); the offer's own read is the second, and it is the one that fails here.
        _storeRows.SetupSequence(s => s.Get(Store, ConfigurationLevels.RecordOnly, It.Is<ConfigurationReadOptions>(o => !o.FillsMembers), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IDataStoreImplementationConfiguration>.Success(Row()))
            .ReturnsAsync(GenericResult<IDataStoreImplementationConfiguration>.Failure(new GenericMessage("the store row is gone")));

        var described = await Gateway().Describe(new DataStoreTarget(Store, Path, Container), TestContext.Current.CancellationToken);

        described.IsFailure.ShouldBeTrue();
        _storeRows.Verify(s => s.Get(Store, ConfigurationLevels.RecordOnly, It.Is<ConfigurationReadOptions>(o => !o.FillsMembers), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "FDW-7367")]
    public async Task AStoreTheHostDeclaresIsNotOfferedAndItsRowIsNeverRead()
    {
        StoreExists(declaredByHost: true);

        var described = await Gateway().Describe(new DataStoreTarget(Store, Path, Container), TestContext.Current.CancellationToken);

        described.IsFailure.ShouldBeTrue();
        described.Code.ShouldBeSameAs(DataServiceResultCodes.ByName("PushdownNotOffered"));
        _storeRows.VerifyNoOtherCalls();
    }
}
