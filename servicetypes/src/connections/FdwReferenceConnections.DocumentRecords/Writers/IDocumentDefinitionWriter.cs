using System;
using System.Collections.Generic;
using Fdw.Collections;
using Fdw.Documents.Records.Abstractions.Definitions;
using Fdw.Results;
using FdwReferenceConnections.DocumentRecords.Sql;

namespace FdwReferenceConnections.DocumentRecords.Writers;

/// <summary>Writes and removes the definitions of one kind (FDW-9096).</summary>
public interface IDocumentDefinitionWriter : ITypeOption<int, IDocumentDefinitionWriter>
{
    /// <summary>Builds the statements that save a definition in a tenant.</summary>
    /// <param name="definition">The definition.</param>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="connection">The connection, which words a refusal.</param>
    /// <returns>The statements, or the refusal of a definition that is not of this kind or states a part wrongly.</returns>
    IGenericResult<IReadOnlyList<RecordStatement>> Save(IScopedDefinition definition, Guid tenantId, MsSqlDocumentRecordConnection connection);

    /// <summary>Builds the statements that remove a definition at the level the ids say; the last one answers the rows it removed.</summary>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="organizationId">The organization, or null for the tenant's own definition.</param>
    /// <param name="definitionId">The definition's Id.</param>
    /// <returns>The statements.</returns>
    IReadOnlyList<RecordStatement> Remove(Guid tenantId, Guid? organizationId, Guid definitionId);
}
