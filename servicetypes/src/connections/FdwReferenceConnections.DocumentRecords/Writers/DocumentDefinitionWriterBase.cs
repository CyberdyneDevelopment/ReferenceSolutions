using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Fdw.Abstractions;
using Fdw.Collections;
using Fdw.Documents.Records.Abstractions.Definitions;
using Fdw.Results;
using FdwReferenceConnections.DocumentRecords.Sql;
using Microsoft.Data.SqlClient;

namespace FdwReferenceConnections.DocumentRecords.Writers;

/// <summary>The writer of one kind of definition: its table, its child tables and the columns it states (FDW-9096).</summary>
[ExcludeFromCodeCoverage]
public abstract class DocumentDefinitionWriterBase : TypeOptionBase<DocumentDefinitionWriterBase>, IDocumentDefinitionWriter
{
    private const string Level = "p.TenantId = @TenantId AND ((@OrganizationId IS NULL AND p.OrganizationId IS NULL) OR p.OrganizationId = @OrganizationId)";

    private readonly string _table;
    private readonly (string Table, string ParentColumn)[] _children;

    /// <summary>Initializes a new instance of the <see cref="DocumentDefinitionWriterBase"/> class.</summary>
    /// <param name="kind">The kind of definition, one of <see cref="DefinitionKinds"/>.</param>
    /// <param name="table">The table that holds it.</param>
    /// <param name="children">The child tables, each with the column that holds the definition's Id.</param>
    protected DocumentDefinitionWriterBase(string kind, string table, params (string Table, string ParentColumn)[] children)
        : base(kind)
    {
        _table = table;
        _children = children;
    }

    /// <inheritdoc/>
    public IGenericResult<IReadOnlyList<RecordStatement>> Save(IScopedDefinition definition, Guid tenantId, MsSqlDocumentRecordConnection connection)
    {
        var filled = Fill(definition, new DefinitionWrite(Name, _table, definition, tenantId), connection);
        return filled.IsFailure || filled.Value is not { } write
            ? filled.ToNewResult<IReadOnlyList<RecordStatement>>()
            : GenericResult<IReadOnlyList<RecordStatement>>.Success(write.Statements());
    }

    /// <inheritdoc/>
    public IReadOnlyList<RecordStatement> Remove(Guid tenantId, Guid? organizationId, Guid definitionId)
    {
        SqlParameter[] Parameters() =>
        [
            RecordStatement.Id("@Id", definitionId),
            RecordStatement.Id("@TenantId", tenantId),
            RecordStatement.Id("@OrganizationId", organizationId),
        ];

        var statements = new List<RecordStatement>();
        foreach (var (table, parentColumn) in _children)
            statements.Add(RecordStatement.Of(
                $"Remove{Name}Children",
                $"DELETE c FROM {table} c JOIN {_table} p ON p.Id = c.{parentColumn} WHERE p.Id = @Id AND {Level};",
                Parameters()));

        statements.Add(RecordStatement.Of($"Remove{Name}", $"DELETE p FROM {_table} p WHERE p.Id = @Id AND {Level};", Parameters()));
        return statements;
    }

    /// <summary>States the columns and child lists of a definition of this kind.</summary>
    /// <param name="definition">The definition.</param>
    /// <param name="write">The write to state them on.</param>
    /// <param name="connection">The connection, which words a refusal.</param>
    /// <returns>The write, or the refusal of a definition that is not of this kind or states a part wrongly.</returns>
    public abstract IGenericResult<DefinitionWrite> Fill(IScopedDefinition definition, DefinitionWrite write, MsSqlDocumentRecordConnection connection);

    /// <summary>Refuses a definition that is not the interface of this kind.</summary>
    /// <param name="definition">The definition.</param>
    /// <param name="expected">The interface the kind's definitions implement.</param>
    /// <param name="connection">The connection, which words the refusal.</param>
    /// <returns>The failure.</returns>
    protected IGenericResult<DefinitionWrite> WrongType(IScopedDefinition definition, string expected, MsSqlDocumentRecordConnection connection) =>
        connection.DefinitionRefused<DefinitionWrite>(Name, definition.Code, $"it does not implement {expected}");

    /// <summary>Refuses a definition that states no value for a part the kind requires.</summary>
    /// <param name="definition">The definition.</param>
    /// <param name="member">The part.</param>
    /// <param name="connection">The connection, which words the refusal.</param>
    /// <returns>The failure.</returns>
    protected IGenericResult<DefinitionWrite> Blank(IScopedDefinition definition, string member, MsSqlDocumentRecordConnection connection) =>
        connection.DefinitionRefused<DefinitionWrite>(Name, definition.Code, $"{member} is blank");

    /// <summary>Succeeds with the write.</summary>
    /// <param name="write">The write.</param>
    /// <returns>The success.</returns>
    protected static IGenericResult<DefinitionWrite> Done(DefinitionWrite write) => GenericResult<DefinitionWrite>.Success(write);
}
