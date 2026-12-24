using System;
using Fdw.Documents.Records.Abstractions.Definitions;
using Fdw.Results;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;

namespace FdwReferenceConnections.DocumentRecords.Rows;

/// <summary>A row of doc.WorkflowStageDefinition (FDW-3731, FDW-9096).</summary>
internal sealed class WorkflowStageDefinitionRow : IWorkflowStageDefinition
{
    /// <summary>Initializes a new instance of the <see cref="WorkflowStageDefinitionRow"/> class.</summary>
    /// <param name="id">The Id.</param>
    /// <param name="code">The Code.</param>
    /// <param name="tenantId">The TenantId, null at the platform.</param>
    /// <param name="organizationId">The OrganizationId, null above an organization.</param>
    /// <param name="locked">Whether the level above may no longer define it again.</param>
    /// <param name="name">The Name.</param>
    /// <param name="documentType">The DocumentType the stage is of.</param>
    /// <param name="order">The StageOrder.</param>
    /// <param name="workflow">The code of the workflow, or null.</param>
    /// <param name="daysAllowed">The days a document may stay in the stage, or null.</param>
    /// <param name="approvedBy">Who approves, or null.</param>
    /// <param name="marks">The code of the mark the stage sets, or null.</param>
    internal WorkflowStageDefinitionRow(Guid id, string code, Guid? tenantId, Guid? organizationId, bool locked, string name, string documentType, int order, string? workflow, int? daysAllowed, IDefinitionPrincipal? approvedBy, string? marks)
    {
        Id = id;
        Code = code;
        TenantId = tenantId;
        OrganizationId = organizationId;
        Locked = locked;
        Name = name;
        DocumentType = documentType;
        Order = order;
        Workflow = workflow;
        DaysAllowed = daysAllowed;
        ApprovedBy = approvedBy;
        Marks = marks;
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
    public string DocumentType { get; }

    /// <inheritdoc/>
    public int Order { get; }

    /// <inheritdoc/>
    public string? Workflow { get; }

    /// <inheritdoc/>
    public int? DaysAllowed { get; }

    /// <inheritdoc/>
    public IDefinitionPrincipal? ApprovedBy { get; }

    /// <inheritdoc/>
    public string? Marks { get; }

    /// <summary>Reads the row the reader is at.</summary>
    /// <param name="reader">The reader at a row.</param>
    /// <param name="logger">The connection's logger.</param>
    /// <returns>The row, or the failure of a stored part that is not what its column says.</returns>
    internal static IGenericResult<IWorkflowStageDefinition> From(SqlDataReader reader, ILogger logger)
    {
        var code = reader.GetString(reader.GetOrdinal("Code"));
        var approvedBy = new DefinitionRowReader(logger, DefinitionKinds.WorkflowStage, code).Principal(reader.StringOrNull("ApprovedByKind"), reader.StringOrNull("ApprovedByValue"), "ApprovedBy");
        if (approvedBy.IsFailure)
            return approvedBy.ToNewResult<IWorkflowStageDefinition>();

        return GenericResult<IWorkflowStageDefinition>.Success(new WorkflowStageDefinitionRow(
            reader.GetGuid(reader.GetOrdinal("Id")),
            code,
            reader.IsDBNull(reader.GetOrdinal("TenantId")) ? null : reader.GetGuid(reader.GetOrdinal("TenantId")),
            reader.IsDBNull(reader.GetOrdinal("OrganizationId")) ? null : reader.GetGuid(reader.GetOrdinal("OrganizationId")),
            reader.GetBoolean(reader.GetOrdinal("Locked")),
            reader.GetString(reader.GetOrdinal("Name")),
            reader.GetString(reader.GetOrdinal("DocumentType")),
            reader.GetInt32(reader.GetOrdinal("StageOrder")),
            reader.StringOrNull("Workflow"),
            reader.IntOrNull("DaysAllowed"),
            approvedBy.Value,
            reader.StringOrNull("Marks")));
    }
}
