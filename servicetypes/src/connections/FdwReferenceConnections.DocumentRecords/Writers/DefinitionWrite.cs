using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Fdw.Documents.Records.Abstractions.Definitions;
using FdwReferenceConnections.DocumentRecords.Sql;
using Microsoft.Data.SqlClient;

namespace FdwReferenceConnections.DocumentRecords.Writers;

/// <summary>
/// The statements that save one definition (FDW-9096): its row at the level its ids say, found by its id inside that level and written in
/// place, or inserted, then each child list replaced in position order. A definition of the same id at another level matches no row here,
/// so its insert is refused by the unique key on Id and the whole unit rolls back; the writer never moves a definition between levels.
/// </summary>
public sealed class DefinitionWrite
{
    private readonly string _kind;
    private readonly string _table;
    private readonly IScopedDefinition _definition;
    private readonly Guid _tenantId;
    private readonly List<(string Column, object? Value)> _columns = [];
    private readonly List<RecordStatement> _children = [];

    /// <summary>Initializes a new instance of the <see cref="DefinitionWrite"/> class.</summary>
    /// <param name="kind">The kind of definition.</param>
    /// <param name="table">The table that holds it.</param>
    /// <param name="definition">The definition.</param>
    /// <param name="tenantId">The tenant it is saved in.</param>
    internal DefinitionWrite(string kind, string table, IScopedDefinition definition, Guid tenantId)
    {
        _kind = kind;
        _table = table;
        _definition = definition;
        _tenantId = tenantId;
    }

    /// <summary>States a column of the definition's own row.</summary>
    /// <param name="column">The column.</param>
    /// <param name="value">The value; null is written as NULL.</param>
    /// <returns>This write.</returns>
    public DefinitionWrite Column(string column, object? value)
    {
        _columns.Add((column, value));
        return this;
    }

    /// <summary>States a principal as its kind column and its value column, both NULL when there is none.</summary>
    /// <param name="kindColumn">The kind column.</param>
    /// <param name="valueColumn">The value column.</param>
    /// <param name="principal">The principal, or null.</param>
    /// <returns>This write.</returns>
    public DefinitionWrite Principal(string kindColumn, string valueColumn, IDefinitionPrincipal? principal) =>
        Column(kindColumn, principal?.Kind.Name).Column(valueColumn, principal?.Value);

    /// <summary>States a workflow point as its kind column and its code column.</summary>
    /// <param name="kindColumn">The kind column.</param>
    /// <param name="codeColumn">The code column.</param>
    /// <param name="point">The point.</param>
    /// <returns>This write.</returns>
    public DefinitionWrite Point(string kindColumn, string codeColumn, IWorkflowPoint point) =>
        Column(kindColumn, point.Kind.Name).Column(codeColumn, point.Code);

    /// <summary>Replaces a child list of the definition: the old rows go and the new ones are written with their position.</summary>
    /// <param name="table">The child table.</param>
    /// <param name="parentColumn">The child column that holds the definition's Id.</param>
    /// <param name="columns">The columns of one child row, after the parent column and Position.</param>
    /// <param name="rows">The rows in position order, each with a value for each column.</param>
    /// <returns>This write.</returns>
    public DefinitionWrite Children(string table, string parentColumn, IReadOnlyList<string> columns, IReadOnlyList<object?[]> rows)
    {
        var set = _children.Count.ToString(CultureInfo.InvariantCulture);
        var parameters = new List<SqlParameter> { RecordStatement.Id("@Id", _definition.Id) };
        var tuples = new List<string>();
        for (var row = 0; row < rows.Count; row++)
        {
            var names = new List<string>();
            for (var column = 0; column < columns.Count; column++)
            {
                var name = string.Create(CultureInfo.InvariantCulture, $"@c{set}_{row}_{column}");
                names.Add(name);
                parameters.Add(RecordStatement.Value(name, rows[row][column]));
            }

            tuples.Add(string.Create(CultureInfo.InvariantCulture, $"(@Id, {row}, {string.Join(", ", names)})"));
        }

        var insert = rows.Count == 0
            ? string.Empty
            : $"INSERT INTO {table} ({parentColumn}, Position, {string.Join(", ", columns)}) VALUES {string.Join(", ", tuples)};";
        _children.Add(RecordStatement.Of($"Save{_kind}Children", $"DELETE FROM {table} WHERE {parentColumn} = @Id; {insert}", [.. parameters]));
        return this;
    }

    /// <summary>Builds the statements: the definition's row first, then each child list.</summary>
    /// <returns>The statements, in the order they run.</returns>
    internal IReadOnlyList<RecordStatement> Statements()
    {
        var set = string.Join(", ", _columns.Select(column => $"{column.Column} = @{column.Column}"));
        var names = string.Join(", ", _columns.Select(column => column.Column));
        var values = string.Join(", ", _columns.Select(column => $"@{column.Column}"));
        var parameters = new List<SqlParameter>
        {
            RecordStatement.Id("@Id", _definition.Id),
            RecordStatement.Value("@Code", _definition.Code),
            RecordStatement.Id("@TenantId", _tenantId),
            RecordStatement.Id("@OrganizationId", _definition.OrganizationId),
            RecordStatement.Value("@Locked", _definition.Locked),
        };
        parameters.AddRange(_columns.Select(column => RecordStatement.Value($"@{column.Column}", column.Value)));

        var row = RecordStatement.Of(
            $"Save{_kind}",
            $"""
            UPDATE {_table}
               SET Code = @Code, Locked = @Locked, {set}, ModifyDate = sysdatetimeoffset(), ModifyBy = suser_sname()
             WHERE Id = @Id AND TenantId = @TenantId AND ((@OrganizationId IS NULL AND OrganizationId IS NULL) OR OrganizationId = @OrganizationId);
            IF @@ROWCOUNT = 0
                INSERT INTO {_table} (Id, Code, TenantId, OrganizationId, Locked, {names})
                VALUES (@Id, @Code, @TenantId, @OrganizationId, @Locked, {values});
            """,
            [.. parameters]);
        return [row, .. _children];
    }
}
