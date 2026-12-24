using System.Collections.Generic;
using System.Linq;
using Fdw.Data.Abstractions;
using Fdw.Data.MsSql;
using Fdw.Results;
using Fdw.Schema;
using Fdw.Services.Connections;
using Fdw.Services.Connections.MsSql.Logging;
using Fdw.Services.Data.Builders;
using Fdw.Services.Data.Logging;
using Microsoft.Extensions.Logging;


namespace FdwReferenceConnections.MsSql;

/// <summary>
/// The SQL Server per-transport <see cref="DataStoreBuilderBase"/>. Builds
/// <see cref="MsSqlTableContainer"/>/<see cref="MsSqlViewContainer"/>/<see cref="MsSqlStoredProcedureContainer"/> nodes with
/// <see cref="MsSqlDataField"/> children and a <see cref="DatabasePath"/> physical address.
/// </summary>
/// <remarks>
/// Why: each <c>DataStoreType</c> supplies its own builder; the MsSql option supplies this one,
/// replacing the never-called <c>DataStoreTypeBase.Build</c> and the hardcoded if-MsSql branch of
/// the three deleted tree builders. Container construction (table vs view) dispatches on the
/// container config's <c>TypeId</c> discriminator — the single permitted storage-type branch, here
/// at the transport boundary where typed variants are created.
/// </remarks>
public sealed class MsSqlDataStoreBuilder : DataStoreBuilderBase
{
    /// <summary>
    /// The six audit columns every FDW table declares by this exact name (databases/CLAUDE.md's
    /// DDL Conventions: "Audit columns on every table"), each DB-DEFAULT-filled
    /// (<c>sysdatetimeoffset()</c>/<c>suser_sname()</c>) and never app-set.
    /// </summary>
    /// <remarks>
    /// FDW-793: <c>DataContainerFieldConfiguration.IsSystemProvided</c> was never set true for these —
    /// authored/discovered field metadata marks only IDENTITY/COMPUTED columns that way, not an
    /// ordinary DEFAULT constraint — so <c>MsSqlInsertTranslator</c>, and the insert a <c>ConfigurationSaveCommand</c>
    /// expands into (both gated on <c>IField.IsSystemProvided</c>), wrote the POCO's C# default (zero date, empty
    /// string) over every implementation-row and cascade-child insert instead of leaving the column
    /// for the DB default to fill. Treating every DEFAULT-bearing column as system-provided would have
    /// been wrong the other way — an ordinary app-settable defaulted column (e.g.
    /// <c>AllowBearerScheme</c>) would have silently stopped accepting an explicit app value. This set
    /// is deliberately narrow: exactly the six columns the DDL convention names, matched by name rather
    /// than a new stored flag, since the convention is a closed, framework-wide contract, not
    /// per-container data.
    /// </remarks>
    private static readonly HashSet<string> AuditManagedColumnNames = new(System.StringComparer.Ordinal)
    {
        "CreateDate", "ModifyDate", "CreateBy", "CreateOnBehalfOf", "ModifyBy", "ModifyOnBehalfOf"
    };

    /// <summary>
    /// Initializes a new instance of the <see cref="MsSqlDataStoreBuilder"/> class.
    /// </summary>
    /// <param name="logger">Logger for build diagnostics.</param>
    public MsSqlDataStoreBuilder(ILogger? logger = null)
        : base(logger)
    {
    }

    /// <inheritdoc />
    protected override IDataField BuildField(DataContainerFieldConfiguration fieldCfg)
    {
        // Why: DataType carries the SQL native type name (e.g. "nvarchar", "int"), resolved by the name SQL Server uses and not
        // by option name, which is capitalised for the keywords (Int, Decimal) (FDW-1588). NotFound sentinel for an
        // unrecognised or missing type — ExplicitType returns null, observable, never a guessed type.
        var nativeType = MsSqlNativeTypeResolver.Resolve(fieldCfg.DataType);

        MsSqlDataStoreBuilderLog.FieldNativeTypeResolved(Logger, fieldCfg.Name, nativeType.Name);

        return new MsSqlDataField(
            name: fieldCfg.Name,
            description: fieldCfg.Description,
            ordinal: fieldCfg.Ordinal,
            isNullable: fieldCfg.IsNullable,
            nativeType: (DataTypeOptionBase)nativeType,
            precision: null,
            scale: null,
            maxLength: fieldCfg.MaxLength,
            collation: null,
            datumType: DatumTypes.ById(fieldCfg.DatumTypeId),
            isSystemProvided: fieldCfg.IsSystemProvided || AuditManagedColumnNames.Contains(fieldCfg.Name),
            hasDefault: fieldCfg.HasDefault);
    }

    /// <summary>
    /// Refuses a store whose configuration gives a container no type, a type ContainerTypes does not hold, or a type the MsSql data store type does not hold (FDW-6387,
    /// FDW-6428). Nothing is assumed for a container: not a table for one that says nothing, and not a table for an option of another connection type. The rule is the
    /// one the store's save asks (<see cref="DataContainerTypeRule"/>), against the container types <see cref="MsSqlDataStoreType"/> states.
    /// </summary>
    /// <param name="config">The store configuration.</param>
    /// <returns>Success, or a failure naming the first container that cannot be built and why.</returns>
    protected override IGenericResult ValidateConfiguration(IDataStoreImplementationConfiguration config)
    {
        foreach (var path in config.Paths)
        {
            foreach (var container in path.Containers)
            {
                var held = DataContainerTypeRule.Check(container, new MsSqlDataStoreType(), Logger);
                if (held.IsFailure)
                    return held;
            }
        }

        return GenericResult.Success();
    }

    /// <inheritdoc />
    protected override IDataContainer BuildContainer(
        DataContainerConfiguration containerCfg,
        IDataNodePath parent,
        IReadOnlyList<IDataField> fields,
        IReadOnlyList<IContainerKey> keys,
        IGenericResult<IReadOnlyList<ReferencingKeyBinding>> referencingKeys)
    {
        // Why: two-part [schema].[object] address — the connection already specifies the database.
        // parent.Name is the schema (the tree-nav path name).
        var dbPath = new DatabasePath(null, parent.Name, containerCfg.Name);

        // Why: MsSql containers expose typed fields; the schema projects MsSqlDataField children
        // (which implement IField). Format defaults Tabular for SQL — the SQL transport's response
        // shape. (FOR JSON/FOR XML output is separate translator feature work, out of scope here.)
        var msSqlFields = fields.OfType<IMsSqlDataField>().ToList();
        var metadata = new Dictionary<string, object>(System.StringComparer.Ordinal);

        MsSqlDataStoreBuilderLog.FieldsResolved(Logger, containerCfg.Name, msSqlFields.Count);

        // Why: the container class follows the container type option the configuration states, resolved once (ValidateConfiguration has
        // refused every other); no text of the TypeId is compared here (FDW-6387). View is read-only; Table is full CRUD; a StoredProcedure is executed and nothing else.
        if (ContainerTypes.ByName(containerCfg.TypeId!) is ViewContainerType)
        {
            MsSqlDataStoreBuilderLog.ContainerSubtypeChosen(Logger, containerCfg.Name, "MsSqlView");
            return new MsSqlViewContainer(
                containerCfg.Name, containerCfg.Description, parent,
                msSqlFields, keys, referencingKeys, dbPath, FormatTypes.Tabular, metadata, Logger);
        }

        if (ContainerTypes.ByName(containerCfg.TypeId!) is StoredProcedureContainerType)
        {
            MsSqlDataStoreBuilderLog.ContainerSubtypeChosen(Logger, containerCfg.Name, "MsSqlStoredProcedure");
            return new MsSqlStoredProcedureContainer(
                containerCfg.Name, containerCfg.Description, parent,
                msSqlFields, keys, referencingKeys, dbPath, FormatTypes.Tabular, metadata, Logger);
        }

        MsSqlDataStoreBuilderLog.ContainerSubtypeChosen(Logger, containerCfg.Name, "MsSqlTable");
        return new MsSqlTableContainer(
            containerCfg.Name, containerCfg.Description, parent,
            msSqlFields, keys, referencingKeys, dbPath, FormatTypes.Tabular, metadata, Logger);
    }
}
