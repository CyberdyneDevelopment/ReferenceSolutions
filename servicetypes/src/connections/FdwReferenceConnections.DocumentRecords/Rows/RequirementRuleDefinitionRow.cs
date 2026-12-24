using System;
using Fdw.Documents.Records.Abstractions.Definitions;
using Fdw.Results;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;

namespace FdwReferenceConnections.DocumentRecords.Rows;

/// <summary>A row of doc.RequirementRuleDefinition (FDW-3731, FDW-9096).</summary>
internal sealed class RequirementRuleDefinitionRow : IRequirementRuleDefinition
{
    /// <summary>Initializes a new instance of the <see cref="RequirementRuleDefinitionRow"/> class.</summary>
    /// <param name="id">The Id.</param>
    /// <param name="code">The Code.</param>
    /// <param name="tenantId">The TenantId, null at the platform.</param>
    /// <param name="organizationId">The OrganizationId, null above an organization.</param>
    /// <param name="locked">Whether the level above may no longer define it again.</param>
    /// <param name="recordKind">The RecordKind the rule is of.</param>
    /// <param name="expectedDocumentType">The ExpectedDocumentType.</param>
    /// <param name="name">The Name.</param>
    /// <param name="assignee">Who the requirement is assigned to, or null.</param>
    /// <param name="dueDays">The days to the due date, or null.</param>
    /// <param name="opensAfter">The code of the rule it opens after, or null.</param>
    internal RequirementRuleDefinitionRow(Guid id, string code, Guid? tenantId, Guid? organizationId, bool locked, string recordKind, string expectedDocumentType, string name, IDefinitionPrincipal? assignee, int? dueDays, string? opensAfter)
    {
        Id = id;
        Code = code;
        TenantId = tenantId;
        OrganizationId = organizationId;
        Locked = locked;
        RecordKind = recordKind;
        ExpectedDocumentType = expectedDocumentType;
        Name = name;
        Assignee = assignee;
        DueDays = dueDays;
        OpensAfter = opensAfter;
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
    public string RecordKind { get; }

    /// <inheritdoc/>
    public string ExpectedDocumentType { get; }

    /// <inheritdoc/>
    public string Name { get; }

    /// <inheritdoc/>
    public IDefinitionPrincipal? Assignee { get; }

    /// <inheritdoc/>
    public int? DueDays { get; }

    /// <inheritdoc/>
    public string? OpensAfter { get; }

    /// <summary>Reads the row the reader is at.</summary>
    /// <param name="reader">The reader at a row.</param>
    /// <param name="logger">The connection's logger.</param>
    /// <returns>The row, or the failure of a stored part that is not what its column says.</returns>
    internal static IGenericResult<IRequirementRuleDefinition> From(SqlDataReader reader, ILogger logger)
    {
        var code = reader.GetString(reader.GetOrdinal("Code"));
        var definition = new DefinitionRowReader(logger, DefinitionKinds.RequirementRule, code);
        var name = definition.Required(reader.GetString(reader.GetOrdinal("Name")), "Name");
        if (name.IsFailure || name.Value is not { } stated)
            return name.ToNewResult<IRequirementRuleDefinition>();

        var assignee = definition.Principal(reader.StringOrNull("AssigneeKind"), reader.StringOrNull("AssigneeValue"), "Assignee");
        if (assignee.IsFailure)
            return assignee.ToNewResult<IRequirementRuleDefinition>();

        return GenericResult<IRequirementRuleDefinition>.Success(new RequirementRuleDefinitionRow(
            reader.GetGuid(reader.GetOrdinal("Id")),
            code,
            reader.IsDBNull(reader.GetOrdinal("TenantId")) ? null : reader.GetGuid(reader.GetOrdinal("TenantId")),
            reader.IsDBNull(reader.GetOrdinal("OrganizationId")) ? null : reader.GetGuid(reader.GetOrdinal("OrganizationId")),
            reader.GetBoolean(reader.GetOrdinal("Locked")),
            reader.GetString(reader.GetOrdinal("RecordKind")),
            reader.GetString(reader.GetOrdinal("ExpectedDocumentType")),
            stated,
            assignee.Value,
            reader.IntOrNull("DueDays"),
            reader.StringOrNull("OpensAfter")));
    }
}
