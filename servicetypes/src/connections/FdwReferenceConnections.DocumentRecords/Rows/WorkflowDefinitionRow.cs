using System;
using Fdw.Documents.Records.Abstractions.Definitions;
using Fdw.Results;
using Microsoft.Data.SqlClient;

namespace FdwReferenceConnections.DocumentRecords.Rows;

/// <summary>A row of doc.WorkflowDefinition (FDW-3731, FDW-9096).</summary>
internal sealed class WorkflowDefinitionRow : IWorkflowDefinition
{
    /// <summary>Initializes a new instance of the <see cref="WorkflowDefinitionRow"/> class.</summary>
    /// <param name="id">The Id.</param>
    /// <param name="code">The Code.</param>
    /// <param name="tenantId">The TenantId, null at the platform.</param>
    /// <param name="organizationId">The OrganizationId, null above an organization.</param>
    /// <param name="locked">Whether the level above may no longer define it again.</param>
    /// <param name="name">The Name.</param>
    /// <param name="description">The Description, or null.</param>
    internal WorkflowDefinitionRow(Guid id, string code, Guid? tenantId, Guid? organizationId, bool locked, string name, string? description)
    {
        Id = id;
        Code = code;
        TenantId = tenantId;
        OrganizationId = organizationId;
        Locked = locked;
        Name = name;
        Description = description;
    }

    /// <inheritdoc/>
    public Guid Id { get; }

    /// <inheritdoc/>
    public string Code { get; }

    /// <inheritdoc/>
    public Guid? TenantId { get; }

    /// <inheritdoc/>
    public Guid? OrganizationId { get; }

    /// <inheritdoc/>
    public bool Locked { get; }

    /// <inheritdoc/>
    public string Name { get; }

    /// <inheritdoc/>
    public string? Description { get; }

    /// <summary>Reads the row the reader is at.</summary>
    /// <param name="reader">The reader at a row.</param>
    /// <returns>The row.</returns>
    internal static IGenericResult<IWorkflowDefinition> From(SqlDataReader reader)
    {
        return GenericResult<IWorkflowDefinition>.Success(new WorkflowDefinitionRow(
            reader.GetGuid(reader.GetOrdinal("Id")),
            reader.GetString(reader.GetOrdinal("Code")),
            reader.IsDBNull(reader.GetOrdinal("TenantId")) ? null : reader.GetGuid(reader.GetOrdinal("TenantId")),
            reader.IsDBNull(reader.GetOrdinal("OrganizationId")) ? null : reader.GetGuid(reader.GetOrdinal("OrganizationId")),
            reader.GetBoolean(reader.GetOrdinal("Locked")),
            reader.GetString(reader.GetOrdinal("Name")),
            reader.StringOrNull("Description")));
    }
}
