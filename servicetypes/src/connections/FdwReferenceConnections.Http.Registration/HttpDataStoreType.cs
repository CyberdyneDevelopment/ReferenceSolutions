using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.Services.Data;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Connections.Http.Paging;
using Fdw.Services.Data.Builders;
using Microsoft.Extensions.Logging;
using Fdw.Services.Connections;

namespace FdwReferenceConnections.Http;

/// <summary>
/// DataStore type for HTTP transports (REST/GeoJSON/etc.).
/// HTTP is a non-SQL transport, so it supplies its own builder, which builds generic
/// DataContainer nodes whose response Format/metadata come from the resolved container config
/// (RecordSelector + format), with an HttpPath physical address carrying the request path, which a run can replace.
/// </summary>
/// <remarks>
/// Why: the redesign requires one per-transport <see cref="IDataStoreBuilder"/> resolved via
/// <see cref="DataStoreTypes"/>.<c>ByName(store.Implementation)</c>. The earlier cleanup deleted the
/// protocol/format-named Rest/Soap/File store types (correctly — those were bogus), but the transport
/// "Http" still needs a DataStoreType so an Http-backed store builds; without it every Http DataStore
/// is dropped at tree build (EventId 5099) and HTTP source reads fail. Body-less: an Http DataStore has
/// no typed body table, so no typed config provider is registered — the base
/// <see cref="DataStoreConfigurationProvider"/> composes the header + cascaded Paths/Containers/Fields.
/// </remarks>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(DataStoreTypes), "Http")]
public sealed class HttpDataStoreType : DataStoreTypeBase<IDataStoreImplementationConfiguration>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="HttpDataStoreType"/> class.
    /// </summary>
    public HttpDataStoreType() : base(
        name: "Http",
        displayName: "HTTP DataStore",
        description: "HTTP/REST data store (transport inherited from an HTTP connection)")
    {

    }

    /// <inheritdoc />
    /// <remarks>
    /// No required services — DataStore instances are assembled by the per-transport
    /// IDataStoreBuilder (SupplyBuilder); the legacy IDataStoreFactory build path was removed.
    /// </remarks>


    /// <inheritdoc />
    // Why: HTTP is a non-SQL transport — it supplies the generic builder (same as FileSystem). The
    // builder builds generic DataContainer nodes whose Format/metadata come from the container config's
    // resolved format and whose physical address is a GenericContainerPath carrying the request path.
    // Why: the transport boundary owns the ConnectionTypes lookup so Fdw.Data.DataNodes (where
    // GenericDataStoreBuilder lives) stays connection-agnostic. ByName on an unknown name yields the
    // NotFound connection type option, whose DefaultResponseFormat is FormatTypes.NotFound — fail-loud
    // preserved, never a silent substitute.
    public override IDataStoreBuilder SupplyBuilder(ILogger? logger = null)
        => new HttpDataStoreBuilder(ConnectionTypes.ByName("Http").DefaultResponseFormat, logger);

    /// <inheritdoc />
    /// <remarks>
    /// An HTTP store's containers are endpoints that can page differently from each other and from their connection (FDW-5562): the rules lay a container's own
    /// style and settings over its connection's and check them with the paging style's own code, the code a read of the container follows.
    /// </remarks>
    public override IContainerPagingRules? ContainerPaging => HttpContainerPagingRules.Instance;

    /// <inheritdoc />
    // Why: an Http store holds Endpoint containers only (FDW-6428).
    public override IReadOnlyList<string> ContainerTypeNames => ["Endpoint"];

    /// <inheritdoc />
    // Why: an Http store is a real store, never a plan only (FDW-8723).
    public override bool IsAbstract => false;

}
