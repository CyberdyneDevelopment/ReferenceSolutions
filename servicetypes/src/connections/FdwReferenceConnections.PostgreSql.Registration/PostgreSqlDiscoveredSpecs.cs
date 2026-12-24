using System;
using System.Collections.Generic;
using System.Linq;
using Fdw.Data.Abstractions;
using Fdw.Results;
using Fdw.Services.Connections.PostgreSql.Discovery;
using Fdw.Services.Data.DataNodes;
using Microsoft.Extensions.Logging;

namespace FdwReferenceConnections.PostgreSql;

/// <summary>
/// Describes what a PostgreSQL schema discovery read as the containers <see cref="DiscoveredContainers"/> assembles, with the keys the
/// catalog declares on each (FDW-6309).
/// </summary>
/// <remarks>
/// What a discovered container carries beside its columns and keys: its schema and container type as metadata. The entries
/// <c>PrimaryKeyColumns</c> (the key is in <see cref="IStorageContainer.Keys"/>), <c>IndexCount</c> and <c>DiscoveredAt</c> are gone with
/// the class that wrote them: nothing read any of them, and the indexes it held were read by nothing either.
/// </remarks>
public static class PostgreSqlDiscoveredSpecs
{
    /// <summary>
    /// Describes one discovered container.
    /// </summary>
    /// <param name="logger">The logger the coded messages are written through.</param>
    /// <param name="schemaName">The schema the container is in.</param>
    /// <param name="discovered">What the discoverer read of the container.</param>
    /// <returns>
    /// The container's spec, typed with the PostgreSqlTable or PostgreSqlView option; a failure when the discovered word maps to no
    /// registered option. The operations a container supports are the option's own.
    /// </returns>
    public static IGenericResult<DiscoveredContainerSpec> ToSpec(ILogger logger, string schemaName, DiscoveredContainer discovered)
    {
        var resolved = PostgreSqlSchemaConversion.GetContainerType(logger, discovered.ContainerType);
        if (resolved.IsFailure || resolved.Value is not { } containerType)
            return resolved.ToNewResult<DiscoveredContainerSpec>();

        return GenericResult<DiscoveredContainerSpec>.Success(new DiscoveredContainerSpec(
            discovered.Name,
            schemaName,
            containerType,
            FormatTypes.Tabular,
            new SimplePath(schemaName, "PostgreSql", schemaName, discovered.Name),
            [.. discovered.Fields.Select(PostgreSqlSchemaConversion.MapToField)],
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
