using Fdw.Commands.Data.Abstractions;
using Fdw.Configuration;
using Fdw.Data.Abstractions;
using Fdw.Data.DataSets;
using Fdw.Data.DataSets.Abstractions;
using Fdw.Results;
using Fdw.Messages;
using Fdw.Services.Data.Abstractions;
using Microsoft.Extensions.Logging.Abstractions;
using Fdw.Abstractions;
namespace Fdw.Services.Data.Tests.DataSet;

/// <summary>
/// Proves the keystone base read composes the full DataSet aggregate — Fields + KeyFields + Sources —
/// via <see cref="DataSetConfigurationProvider"/>.Get(id). Children load via a JOIN keyed off the owner's
/// metadata Physical (RowId) + Logical (Id) key columns (RowId is DB-managed and invisible to the POCOs),
/// filtered by the owner's durable Id, with the robust descriptor match (container ↔
/// ConfigurationCommand.ContainerName) bridging the DataSetFieldConfiguration ↔ data.DataSetField name
/// divergence. Also asserts SourceIds derives from Sources.
/// </summary>
public sealed class DataSetAggregateCompositionTests
{
    private const string Implementation = "MsSql";

    private static readonly Guid DataSetId = Guid.NewGuid();
    private static readonly Guid Source1Id = Guid.NewGuid();
    private static readonly Guid Source2Id = Guid.NewGuid();
    private static readonly Guid FieldBId = Guid.NewGuid();
    private const string DataSetText = "The data set the composition test reads";
    private const string FieldBText = "The second field of the data set";

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public async Task GetComposesFieldsKeyFieldsSourcesViaBaseMechanism()
    {
        var gateway = new AggregateGateway();
        var implementationProvider = new SimpleDataSetConfigurationProvider(
            NullLogger<SimpleDataSetConfigurationProvider>.Instance,
            GatewayProviderFor(gateway),
            "PlatformConfiguration", "data", "SimpleDataSetConfiguration");
        var provider = new DataSetConfigurationProvider(
            NullLogger<DataSetConfigurationProvider>.Instance,
            GatewayProviderFor(gateway),
            "PlatformConfiguration", "data", "DataSet", new Fdw.Services.Configuration.UnavailablePlacement(),
            // Why strict: a read never writes a description, so any call to the writer is a defect the test must see, not a null result it hides.
            new Moq.Mock<Fdw.Services.Descriptions.IDescriptionWriter>(Moq.MockBehavior.Strict).Object,
            new DescribedReader(),
            // FDW-8143: a read of one data set takes its own description from the query parts.
            OwnDescription(),
            // The Transformation domain closes the attachments of field mappings a write removes (FDW-8006). Strict: this read removes none.
            new Moq.Mock<Fdw.Services.Data.Transformations.ITransformationAttachmentProvider>(Moq.MockBehavior.Strict).Object,
            // The data store domain, whose containers a save checks its columns against (FDW-8596). Strict: this read saves nothing.
            new System.Lazy<Fdw.Services.Data.IDataStoreConfigurationProvider>(() => new Moq.Mock<Fdw.Services.Data.IDataStoreConfigurationProvider>(Moq.MockBehavior.Strict).Object), new Fdw.Services.Configuration.UnavailableAppLinks());
        provider.Register(Implementation, implementationProvider);

        var result = await provider.Get(DataSetId, TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue(result.CurrentMessage);
        result.Value.ShouldNotBeNull();
        result.Value!.Fields.Count.ShouldBe(3);
        result.Value.KeyFields.Count.ShouldBe(1);
        result.Value.Sources.Count.ShouldBe(2);
        // SourceIds is computed from the composed Sources.
        result.Value.SourceIds.ShouldBe(new[] { Source1Id, Source2Id }, ignoreOrder: true);
        // FDW-6208: the read fills each description from the descriptions table, once for the set; a field with no entry keeps none.
        result.Value.Description.ShouldBe(DataSetText);
        result.Value.Fields.Single(field => field.Id == FieldBId).Description.ShouldBe(FieldBText);
        result.Value.Fields.Where(field => field.Id != FieldBId).ShouldAllBe(field => field.Description == null);
    }

    private static Fdw.Services.Descriptions.IDescriptionQueries OwnDescription()
    {
        var queries = new Moq.Mock<Fdw.Services.Descriptions.IDescriptionQueries>(Moq.MockBehavior.Strict);
        queries
            .Setup(q => q.OwnTexts("DataSet", Moq.It.IsAny<IReadOnlyCollection<Guid>>(), Moq.It.IsAny<CancellationToken>()))
            .ReturnsAsync(Fdw.Results.GenericResult<IReadOnlyDictionary<Guid, string>>.Success(new Dictionary<Guid, string> { [DataSetId] = DataSetText }));
        return queries.Object;
    }

    // Why hand-written and not Mock.Of: a bare Moq stand-in answers a result-returning method with a result the provider cannot use, so the read
    // fails for a reason that is not the code under test. This reader states what it answers, and any method the read does not use throws.
    private sealed class DescribedReader : Fdw.Services.Descriptions.Abstractions.IDescriptionReader
    {
        private static Fdw.Services.Descriptions.Abstractions.DescriptionEntry Entry(string type, Guid thingId, string name, Guid? ownerId, string text)
            => new(new Fdw.Services.Descriptions.Abstractions.DescriptionKey(type, "Text", thingId, "en"), name,
                ownerId is { } owner ? new Fdw.Services.Descriptions.Abstractions.DescriptionOwner(owner, "DS1") : null, text);

        public Task<IGenericResult<IReadOnlyDictionary<Guid, Fdw.Services.Descriptions.Abstractions.DescriptionEntry>>> ReadMany(
            string type, string subType, IReadOnlyCollection<Guid> thingIds, CancellationToken cancellationToken = default)
        {
            type.ShouldBe("DataSet");
            IReadOnlyDictionary<Guid, Fdw.Services.Descriptions.Abstractions.DescriptionEntry> found = thingIds.Contains(DataSetId)
                ? new Dictionary<Guid, Fdw.Services.Descriptions.Abstractions.DescriptionEntry> { [DataSetId] = Entry(type, DataSetId, "DS1", null, DataSetText) }
                : new Dictionary<Guid, Fdw.Services.Descriptions.Abstractions.DescriptionEntry>();
            return Task.FromResult(GenericResult<IReadOnlyDictionary<Guid, Fdw.Services.Descriptions.Abstractions.DescriptionEntry>>.Success(found));
        }

        public Task<IGenericResult<IReadOnlyDictionary<Guid, Fdw.Services.Descriptions.Abstractions.DescriptionEntry>>> ReadOwnedBy(
            string type, string subType, IReadOnlyCollection<Guid> ownerIds, CancellationToken cancellationToken = default)
        {
            type.ShouldBe("DataSetField");
            IReadOnlyDictionary<Guid, Fdw.Services.Descriptions.Abstractions.DescriptionEntry> found = ownerIds.Contains(DataSetId)
                ? new Dictionary<Guid, Fdw.Services.Descriptions.Abstractions.DescriptionEntry> { [FieldBId] = Entry(type, FieldBId, "B", DataSetId, FieldBText) }
                : new Dictionary<Guid, Fdw.Services.Descriptions.Abstractions.DescriptionEntry>();
            return Task.FromResult(GenericResult<IReadOnlyDictionary<Guid, Fdw.Services.Descriptions.Abstractions.DescriptionEntry>>.Success(found));
        }

        public Task<IGenericResult> Fill<T>(string type, string subType, IReadOnlyList<T> things, Func<T, Guid> idOf, Action<T, string> fill, CancellationToken cancellationToken = default)
            => throw new NotSupportedException("The data set read does not call Fill.");

        public Task<IGenericResult<IReadOnlyCollection<Guid>>> Find(string type, string subType, string text, CancellationToken cancellationToken = default)
            => throw new NotSupportedException("The data set read does not call Find.");

        public Task<IGenericResult<IReadOnlyList<Fdw.Services.Descriptions.Abstractions.DescriptionVersion>>> Versions(string type, string subType, Guid thingId, CancellationToken cancellationToken = default)
            => throw new NotSupportedException("The data set read does not call Versions.");
    }

    // Why hand-written: exercises the real read — header read by [Id], then by-type child reads JOINed
    // to the owner (owner.RowId = child.DataSetRowId) and filtered by the owner's durable Id, matched
    // via each child's ConfigurationCommand.ContainerName.
    private sealed class AggregateGateway : IConfigurationGateway
    {
        /// <summary>The connection this fake stands in for.</summary>
        public string ConnectionName => "PlatformConfiguration";

        /// <summary>Targets this fake was asked to invalidate, in call order.</summary>
        public List<DataStoreTarget> Invalidated { get; } = [];

        public void InvalidateCachedResults(DataStoreTarget target) => Invalidated.Add(target);

        private readonly IReadOnlyList<IDataStore> _stores;
        private readonly List<DataSetDomainConfiguration> _domainRows;
        private readonly List<SimpleDataSetConfiguration> _datasets;
        private readonly List<DataSetFieldConfiguration> _fields;
        private readonly List<DataSetKeyFieldConfiguration> _keyFields;
        private readonly List<DataSetSourceConfiguration> _sources;

        // The rows of the tree below, by container: the domain row, the implementation row hanging from it, and its children hanging from that.
        private Dictionary<string, List<Dictionary<string, object?>>> Rows { get; } = new(StringComparer.Ordinal);

        private static Dictionary<string, object?> Row(int rowId, params (string Column, object? Value)[] columns)
        {
            var row = new Dictionary<string, object?>(StringComparer.Ordinal) { ["RowId"] = rowId };
            foreach (var (column, value) in columns)
                row[column] = value;

            return row;
        }

        // A row is selected when every In condition names a column it holds the value of, as a store compares them.
        private static bool Selected(IDataCommand command, Dictionary<string, object?> row)
        {
            if (command is not IQueryCommand { Filter.Root: { } root })
                return true;

            return Conditions(root)
                .Where(c => string.Equals(c.Operator.SqlOperator, "IN", StringComparison.Ordinal) && c.Value is System.Collections.IEnumerable and not string)
                .All(c => row.TryGetValue(c.PropertyName, out var value)
                          && ((System.Collections.IEnumerable)c.Value!).Cast<object?>().Any(wanted => string.Equals(Text(wanted), Text(value), StringComparison.Ordinal)));
        }

        private static string Text(object? value) => Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;

        private static IEnumerable<global::Fdw.Data.Abstractions.FilterCondition> Conditions(global::Fdw.Data.Abstractions.IFilterNode node)
        {
            if (node is global::Fdw.Data.Abstractions.FilterCondition condition)
            {
                yield return condition;
                yield break;
            }

            if (node is global::Fdw.Data.FilterGroup group)
            {
                foreach (var nested in group.Nodes.SelectMany(Conditions))
                    yield return nested;
            }
        }

        public AggregateGateway()
        {
            _domainRows = [new DataSetDomainConfiguration { Id = DataSetId, Name = "DS1", Domain = "DataSet", Implementation = DataSetAggregateCompositionTests.Implementation }];
            _datasets = [new SimpleDataSetConfiguration { Id = DataSetId, Name = "DS1" }];
            _fields =
            [
                new DataSetFieldConfiguration { Id = Guid.NewGuid(), Name = "A", Ordinal = 0 },
                new DataSetFieldConfiguration { Id = FieldBId, Name = "B", Ordinal = 1 },
                new DataSetFieldConfiguration { Id = Guid.NewGuid(), Name = "C", Ordinal = 2 }
            ];
            _keyFields = [new DataSetKeyFieldConfiguration { Id = Guid.NewGuid(), KeyName = "PK", KeyType = "Surrogate" }];
            _sources =
            [
                new DataSetSourceConfiguration { Id = Source1Id, SourceName = "Primary" },
                new DataSetSourceConfiguration { Id = Source2Id, SourceName = "Fallback" }
            ];
            _stores = [BuildTree()];

            Rows["DataSet"] = [Row(1, ("Id", DataSetId), ("Name", "DS1"))];
            Rows["SimpleDataSetConfiguration"] = [Row(11, ("DataSetRowId", 1), ("Id", DataSetId), ("Name", "DS1"))];
            Rows["DataSetField"] = [.. _fields.Select((f, i) => Row(21 + i, ("SimpleDataSetConfigurationRowId", 11), ("Id", f.Id), ("Name", f.Name), ("Ordinal", f.Ordinal)))];
            Rows["DataSetKeyField"] = [.. _keyFields.Select((k, i) => Row(31 + i, ("SimpleDataSetConfigurationRowId", 11), ("Id", k.Id), ("KeyName", k.KeyName), ("KeyType", k.KeyType)))];
            Rows["DataSetSource"] = [.. _sources.Select((src, i) => Row(41 + i, ("SimpleDataSetConfigurationRowId", 11), ("Id", src.Id), ("SourceName", src.SourceName)))];
        }

        public IReadOnlyList<IDataStore> DataStores => _stores;

        /// <inheritdoc/>
        public Guid? SystemContextTenant => null;

        /// <inheritdoc/>
        public Guid? ActiveTenant => null;

        public Task<IGenericResult<T>> Execute<T>(IDataCommand command, DataStoreTarget target, bool useCache, CancellationToken cancellationToken = default)
            // Why: test double — useCache not exercised in dataset composition tests; delegates to existing implementation.
            => Execute<T>(command, target, cancellationToken);

        public Task<IGenericResult<T>> Execute<T>(IDataCommand command, DataStoreTarget target, CancellationToken cancellationToken = default)
        {
            // Why DataSetDomainConfiguration: since 1.6.0 (FDW-6115) the data set provider's base reads the domain rows as its own domain record type.
            if (typeof(T) == typeof(IEnumerable<DataSetDomainConfiguration>))
                return Task.FromResult(GenericResult<T>.Success((T)(object)_domainRows.AsEnumerable()));
            if (typeof(T) == typeof(IEnumerable<SimpleDataSetConfiguration>))
                return Task.FromResult(GenericResult<T>.Success((T)(object)_datasets.AsEnumerable()));
            // Why: PopulateFieldMappings queries DataSetFieldMappingConfiguration per source;
            // return a typed empty enumerable so the cast succeeds and FieldMappings remains empty.
            if (typeof(T) == typeof(IEnumerable<DataSetFieldMappingConfiguration>))
                return Task.FromResult(GenericResult<T>.Success((T)(object)Enumerable.Empty<DataSetFieldMappingConfiguration>()));

            // FDW-4254: a read by durable id is the set read of one, so the store answers with rows as columns, selected by the In conditions the
            // read carries, with the physical RowId on each and the RowId of the row each child hangs from.
            if (typeof(T) == typeof(IEnumerable<Dictionary<string, object?>>))
            {
                var held = Rows.GetValueOrDefault(target.Container) ?? [];
                var selected = held.Where(row => Selected(command, row)).Select(row => new Dictionary<string, object?>(row, StringComparer.Ordinal)).ToList();
                return Task.FromResult(GenericResult<T>.Success((T)(object)selected));
            }

            return Task.FromResult(GenericResult<T>.Failure(new GenericMessage($"Unhandled type {typeof(T)} in AggregateGateway stub")));
        }

        public Task<IGenericResult<IEnumerable<object>>> Execute(IDataCommand command, DataStoreTarget target, Type rowType, CancellationToken cancellationToken = default)
        {
            if (rowType == typeof(DataSetFieldConfiguration))
                return Task.FromResult(GenericResult<IEnumerable<object>>.Success(_fields.Cast<object>()));
            if (rowType == typeof(DataSetKeyFieldConfiguration))
                return Task.FromResult(GenericResult<IEnumerable<object>>.Success(_keyFields.Cast<object>()));
            if (rowType == typeof(DataSetSourceConfiguration))
                return Task.FromResult(GenericResult<IEnumerable<object>>.Success(_sources.Cast<object>()));
            return Task.FromResult(GenericResult<IEnumerable<object>>.Success(Enumerable.Empty<object>()));
        }

        public Task<IGenericResult> Execute(IDataCommand command, DataStoreTarget target, CancellationToken cancellationToken = default)
            => Task.FromResult<IGenericResult>(GenericResult.Success());

        public Task<IGenericResult<T>> Execute<T>(IDataCommand command, DataSetTarget target, CancellationToken cancellationToken = default)
            => Task.FromResult(GenericResult<T>.Failure(new GenericMessage("DataSet routing not used in this test")));

        // Why: streaming record-source cursor is not exercised by this test double.
        public Task<IGenericResult<Fdw.Data.RowSources.Abstractions.IRecordSource<Fdw.Data.RowSources.Abstractions.DataRecord>>> OpenRecordSource(IDataCommand command, DataStoreTarget target, CancellationToken cancellationToken = default)
            => throw new System.NotImplementedException();

        public Task<IGenericResult<Fdw.Data.RowSources.Abstractions.IRecordSource<Fdw.Data.RowSources.Abstractions.DataRecord>>> OpenRecordSource(IDataCommand command, DataSetTarget target, CancellationToken cancellationToken = default)
            => throw new System.NotImplementedException();

        public Task<IGenericResult<IDataGatewayTransaction>> BeginTransaction(string connectionName, CancellationToken cancellationToken = default)
            => Task.FromResult(GenericResult<IDataGatewayTransaction>.Failure(new GenericMessage("Transactions not used in this test")));

        public Task<IGenericResult<T>> Execute<T>(IVectorizedDataCommand<T> command, DataStoreTarget target, CancellationToken cancellationToken = default)
            => Task.FromResult(GenericResult<T>.Failure(new GenericMessage("Vectorized commands not used in this test")));

        private IDataStore BuildTree()
        {
            // The tree ConfigurationDb's data.* DDL declares: the implementation row owns every child
            // collection (on SimpleDataSetConfigurationRowId); a field owns its value maps and a source its
            // field mappings. An owner is found only through the keys that reference it.
            var valueMapContainer = Leaf("DataSetFieldValueMap");
            var fieldMappingContainer = Leaf("DataSetFieldMapping");
            var fieldContainer = Container("DataSetField", [Binding("DataSetFieldRowId", valueMapContainer)], Identity("DataSetField"));
            var sourceContainer = Container("DataSetSource", [Binding("DataSetSourceRowId", fieldMappingContainer)], Identity("DataSetSource"));
            var keyFieldContainer = Leaf("DataSetKeyField");
            var aggregateContainer = Leaf("DataSetAggregate");
            var joinContainer = Leaf("DataSetJoin");
            // FDW-4997: a data set's own filter conditions hang from the implementation row like its other children (data.DataSetFilter).
            var filterContainer = Leaf("DataSetFilter");

            var domainReferencing = new List<ReferencingKeyBinding>();
            var domainContainer = Container("DataSet", domainReferencing, Identity("DataSet"));
            var dataSetContainer = Container("SimpleDataSetConfiguration",
            [
                Binding("SimpleDataSetConfigurationRowId", aggregateContainer),
                Binding("SimpleDataSetConfigurationRowId", fieldContainer),
                Binding("SimpleDataSetConfigurationRowId", keyFieldContainer),
                Binding("SimpleDataSetConfigurationRowId", sourceContainer),
                Binding("SimpleDataSetConfigurationRowId", filterContainer),
            ],
            [
                Key("Physical", "PK_SimpleDataSetConfiguration", "RowId", null),
                Key("Logical", "AK_DataSetImplementation", "Id", null),
                Key("Foreign", "FK_SimpleDataSetConfiguration_DataSet", "DataSetRowId", domainContainer),
            ]);
            domainReferencing.Add(Binding("DataSetRowId", dataSetContainer));

            var path = new Mock<IDataNodePath>();
            path.Setup(p => p.Name).Returns("data");
            var containers = new List<IDataContainer>
            {
                dataSetContainer, domainContainer, fieldContainer, keyFieldContainer, sourceContainer,
                aggregateContainer, joinContainer, valueMapContainer, fieldMappingContainer, filterContainer,
            };
            path.Setup(p => p.Containers).Returns(containers);
            path.Setup(p => p.Container(It.IsAny<string>())).Returns((string n) =>
            {
                var c = containers.FirstOrDefault(x => string.Equals(x.Name, n, StringComparison.Ordinal));
                return c is null ? GenericResult<IDataContainer>.Failure(new GenericMessage("nf")) : GenericResult<IDataContainer>.Success(c);
            });
            foreach (var c in containers)
                Mock.Get(c).Setup(x => x.Parent).Returns(path.Object);

            var store = new Mock<IDataStore>();
            store.Setup(s => s.Name).Returns("PlatformConfiguration");
            store.Setup(s => s.Paths).Returns(new List<IDataNodePath> { path.Object });
            store.Setup(s => s.Path(It.IsAny<string>())).Returns((string n) =>
                string.Equals(n, "data", StringComparison.Ordinal)
                    ? GenericResult<IDataNodePath>.Success(path.Object)
                    : GenericResult<IDataNodePath>.Failure(new GenericMessage("nf")));
            return store.Object;
        }

        private static IReadOnlyList<IContainerKey> Identity(string name)
            => [Key("Physical", $"PK_{name}", "RowId", null), Key("Logical", $"AK_{name}", "Id", null)];

        private static IDataContainer Leaf(string name) => Container(name, [], Identity(name));

        private static IDataContainer Container(
            string name, IReadOnlyList<ReferencingKeyBinding> referencing, IReadOnlyList<IContainerKey>? keys)
        {
            var c = new Mock<IDataContainer>();
            c.Setup(x => x.Name).Returns(name);
            c.Setup(x => x.Keys).Returns(keys ?? new List<IContainerKey>());
            c.Setup(x => x.Nodes).Returns(new List<IDataNode>());
            c.Setup(x => x.ReferencingKeys).Returns(
                GenericResult<IReadOnlyList<ReferencingKeyBinding>>.Success(referencing));
            return c.Object;
        }

        private static ReferencingKeyBinding Binding(string fkColumn, IDataContainer owner)
        {
            var field = new Mock<global::Fdw.Data.Abstractions.IDataField>();
            field.Setup(f => f.Name).Returns(fkColumn);
            // An owner is found by the key that references its Physical key (RowId).
            var referenced = new Mock<global::Fdw.Data.Abstractions.IDataField>();
            referenced.Setup(f => f.Name).Returns("RowId");
            var keyField = new Mock<IContainerKeyField>();
            keyField.Setup(k => k.LocalField).Returns(field.Object);
            keyField.Setup(k => k.ReferencedField).Returns(referenced.Object);
            var key = new Mock<IContainerKey>();
            key.Setup(k => k.KeyName).Returns($"FK_{fkColumn}_{owner.Name}");
            key.Setup(k => k.KeyFields).Returns(new List<IContainerKeyField> { keyField.Object });
            return new ReferencingKeyBinding(key.Object, owner);
        }

        private static IContainerKey Key(string keyType, string keyName, string localField, IDataContainer? referenced)
        {
            var field = new Mock<global::Fdw.Data.Abstractions.IDataField>();
            field.Setup(f => f.Name).Returns(localField);
            var keyField = new Mock<IContainerKeyField>();
            keyField.Setup(k => k.LocalField).Returns(field.Object);
            // Why: KeyType is the abstract KeyTypeBase TypeOption — use the real concrete instances so
            // FindKeyFieldName reads the genuine Name ("Physical"/"Logical").
            global::Fdw.Data.Abstractions.KeyTypeBase kt = keyType switch
            {
                "Foreign" => new global::Fdw.Data.Abstractions.ForeignKeyType(),
                "Physical" => new global::Fdw.Data.Abstractions.PhysicalKeyType(),
                "Logical" => new global::Fdw.Data.Abstractions.LogicalKeyType(),
                _ => throw new ArgumentOutOfRangeException(nameof(keyType), keyType, "unsupported key type in test")
            };
            var key = new Mock<IContainerKey>();
            key.Setup(k => k.KeyType).Returns(kt);
            key.Setup(k => k.KeyName).Returns(keyName);
            key.Setup(k => k.KeyFields).Returns(new List<IContainerKeyField> { keyField.Object });
            key.Setup(k => k.ReferencedContainer).Returns(referenced);
            return key.Object;
        }

        // The fixture addresses every call; a gateway's generic command surface carries no address,
        // so nothing here routes one and reaching these would be the test lying about the seam.
        string IPlatformService.Id => "AggregateGateway";

        string IPlatformService.ServiceType => "DataGateway";

        bool IPlatformService.IsAvailable => true;

        Task<IGenericResult<T>> IGenericService.Execute<T>(IGenericCommand command, CancellationToken cancellationToken)
            => throw new NotSupportedException("This fixture routes by target, never by a bare command.");

        Task<IGenericResult> IGenericService.Execute(IGenericCommand command, CancellationToken cancellationToken)
            => throw new NotSupportedException("This fixture routes by target, never by a bare command.");
    }

    // Why the gateway answers for any connection: these tests exercise what a provider does with
    // its gateway, not which one it selects.
    private static IConfigurationGatewayProvider GatewayProviderFor(IConfigurationGateway gateway)
        => new AnyConnectionGateways(gateway);

    private sealed class AnyConnectionGateways : IConfigurationGatewayProvider
    {
        private readonly IConfigurationGateway _gateway;
        public AnyConnectionGateways(IConfigurationGateway gateway) => _gateway = gateway;
        public int KeyChunkSize => 1000;

        public IGenericResult<IConfigurationGateway> Get(string connectionName)
            => GenericResult<IConfigurationGateway>.Success(_gateway);
        public IGenericResult Register(IConfigurationGateway gateway) => GenericResult.Success();
    }

}
