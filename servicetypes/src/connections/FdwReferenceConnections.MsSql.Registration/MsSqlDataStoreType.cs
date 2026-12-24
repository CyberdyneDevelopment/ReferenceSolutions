using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.Services.Connections;
using Fdw.Services.Data.Abstractions;
using Microsoft.Extensions.Logging;

namespace FdwReferenceConnections.MsSql;

/// <summary>
/// DataStore type for Microsoft SQL Server.
/// Provides container building using TableContainer, ViewContainer, and DatabasePath.
/// </summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(DataStoreTypes), "MsSql")]
public sealed class MsSqlDataStoreType : DataStoreTypeBase<IDataStoreImplementationConfiguration>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="MsSqlDataStoreType"/> class.
    /// </summary>
    public MsSqlDataStoreType() : base(
        name: "MsSql",
        displayName: "SQL Server DataStore",
        description: "Microsoft SQL Server data store")
    {

    }

    /// <inheritdoc />
    /// <remarks>
    /// Nothing to register. MsSql has no DataStore typed body.
    /// </remarks>


    /// <inheritdoc />
    // Why: the MsSql transport supplies its FK-aware, typed-field builder. Replaces the never-called
    // per-container Build that returned TableContainer/ViewContainer (both deleted by the redesign).
    public override IDataStoreBuilder SupplyBuilder(ILogger? logger = null)
        => new MsSqlDataStoreBuilder(logger);

    /// <inheritdoc />
    // Why: the container types its builder builds (FDW-6428). A Function is a MsSql option but has no container class, so a store does not hold one; a StoredProcedure has one (FDW-6682), run only by ExecuteProcedureCommand.
    public override IReadOnlyList<string> ContainerTypeNames => ["Table", "View", "StoredProcedure"];

    /// <inheritdoc />
    // Why: a MsSql store is a real store, never a plan only (FDW-8723).
    public override bool IsAbstract => false;

}
