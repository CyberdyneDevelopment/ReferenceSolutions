using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Fdw.Data.Abstractions;
using Fdw.Data.MsSql;
using Fdw.Results;
using Fdw.Schema;
using Fdw.Services.Connections.MsSql.Discovery;
using Fdw.Services.Connections.MsSql.Logging;
using Fdw.Services.Data.DataNodes;
using Microsoft.Extensions.Logging;

namespace FdwReferenceConnections.MsSql.Discovery;

/// <summary>
/// Shared static helpers for converting MsSql schema discovery results to FDW container/field types.
/// Used by <c>MsSqlConnectionType</c> for the direct-connection discovery path.
/// </summary>
[ExcludeFromCodeCoverage]
public static class MsSqlSchemaConversion
{
    /// <summary>Maps a <see cref="DiscoveredField"/> to an <see cref="IField"/>.</summary>
    public static IField MapToField(DiscoveredField discovered)
    {
        var converter = MsSqlConverters.BySourceType(discovered.SqlType.ToLowerInvariant());
        var clrType = converter.TargetClrType;
        var nativeType = MsSqlNativeTypeResolver.Resolve(discovered.SqlType);

        if (discovered.IsNullable && clrType.IsValueType)
            clrType = typeof(Nullable<>).MakeGenericType(clrType);

        return new Field
        {
            Name = discovered.Name,
            // The column's type as SQL Server reports it, recorded as the container field's DataType, and the portable type its
            // native type normalizes to, recorded as its FrameworkDataType; a type FDW has no native type for stays unstated (FDW-1588).
            FieldType = new SimpleFieldType
            {
                TypeName = discovered.SqlType,
                ClrType = clrType
            },
            ExplicitType = nativeType == MsSqlNativeTypes.NotFound ? null : nativeType.AbstractType,
            // Why: IsPrimaryKey removed from Field — PK identity carried in KeyField tables. A primary key
            // is Identifier and never DbKey (FDW-988): the catalog cannot tell a meaningless row number from
            // a business id the database assigns (an OrderId IDENTITY), and DbKey withholds the column from
            // every default read. Hiding a key is a person's decision, not discovery's. Every other column
            // stays NotYetTyped: the catalog cannot tell a measure from an attribute.
            Role = discovered.IsPrimaryKey ? DatumTypes.Identifier : DatumTypes.NotYetTyped,
            IsNullable = discovered.IsNullable,
            IsIdentity = discovered.IsIdentity,
            IsComputed = discovered.IsComputed,
            TypeSystemId = "MsSql",
            ConverterTypeId = converter.Id
        };
    }

    /// <summary>
    /// Resolves the container type option a SQL Server discovery gives what it found (FDW-6309, FDW-6387).
    /// </summary>
    /// <param name="logger">The logger the coded messages are written through.</param>
    /// <param name="discoveredWord">The word the discoverer wrote for what it found. A discovery fact, not an option name.</param>
    /// <returns>
    /// This connection type's own option: <c>Table</c>, <c>View</c> or <c>StoredProcedure</c>; a failure when the word maps to none, and a
    /// failure when ContainerTypes does not hold the option (the lookup answers the NotFound placeholder, which is never used as a type).
    /// The operations a container supports are the option's own, <see cref="IContainerType.SupportedOperations"/>.
    /// </returns>
    public static IGenericResult<IContainerType> GetContainerType(ILogger logger, string discoveredWord)
    {
        var option = ContainerTypes.ByName(discoveredWord);
        return ReferenceEquals(option, ContainerTypes.NotFound)
            ? GenericResult<IContainerType>.Failure(MsSqlSchemaDiscoveryLog.ContainerTypeWordNotMapped(logger, discoveredWord))
            : GenericResult<IContainerType>.Success(option);
    }

    /// <summary>
    /// Describes one discovered container, with the keys the catalog declares on it, for <see cref="DiscoveredContainers"/> to assemble
    /// (FDW-6309).
    /// </summary>
    /// <param name="logger">The logger the coded messages are written through.</param>
    /// <param name="schemaName">The schema the container is in.</param>
    /// <param name="discovered">What the discoverer read of the container.</param>
    /// <returns>The container's spec; a failure when its container type word maps to no registered option.</returns>
    /// <remarks>
    /// What a discovered container carries beside its columns and keys: its schema and container type as metadata. The entries
    /// <c>PrimaryKeyColumns</c> (the key is in <see cref="IStorageContainer.Keys"/>), <c>IndexCount</c> and <c>DiscoveredAt</c> are gone
    /// with the class that wrote them: nothing read any of them, and the indexes it held were read by nothing either.
    /// </remarks>
    public static IGenericResult<DiscoveredContainerSpec> ToSpec(ILogger logger, string schemaName, DiscoveredContainer discovered)
    {
        var resolved = GetContainerType(logger, discovered.ContainerType);
        if (resolved.IsFailure || resolved.Value is not { } containerType)
            return resolved.ToNewResult<DiscoveredContainerSpec>();

        return GenericResult<DiscoveredContainerSpec>.Success(new DiscoveredContainerSpec(
            discovered.Name,
            schemaName,
            containerType,
            FormatTypes.Tabular,
            new SimplePath(schemaName, "Sql", schemaName, discovered.Name),
            [.. discovered.Fields.Select(MapToField)],
            new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["SchemaName"] = schemaName,
                ["ContainerType"] = containerType.Name,
            },
            discovered.PrimaryKeyColumns,
            [.. discovered.ForeignKeys.Select(foreignKey => new DiscoveredForeignKeySpec(
                foreignKey.Name,
                [.. foreignKey.Columns.OrderBy(column => column.Ordinal).Select(column => new DiscoveredForeignKeySpecColumn(column.ColumnName, column.ReferencedColumnName))],
                foreignKey.ReferencedSchema,
                foreignKey.ReferencedTable))]));
    }
}
