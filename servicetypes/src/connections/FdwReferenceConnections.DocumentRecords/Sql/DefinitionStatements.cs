using System;

namespace FdwReferenceConnections.DocumentRecords.Sql;

/// <summary>
/// The reads of the document definitions that bear on an organization (FDW-3731, FDW-3398): the platform's, its tenant's and, when an
/// organization is named, the organization's. FDW's <c>ScopedDefinitions</c> decides which of them is in force; this answers the rows.
/// </summary>
internal static class DefinitionStatements
{
    // A definition's child rows come back with it as the JSON of a FOR JSON subquery in position order, so one statement reads one consistent
    // snapshot of a definition and its lists; a definition with no child row gets NULL, which the row reader reads as an empty list.
    private const string DocumentTypeColumns = """
        , Name, Description, Workflow, CustodianKind, CustodianValue, Classification, HideAfterRecordedDays, PurgeAfterHiddenDays, SettingsJson,
        (SELECT a.AttributeCode AS attributeCode, a.Required AS required, a.Searchable AS searchable
           FROM doc.DocumentTypeAttribute a WHERE a.DocumentTypeDefinitionId = t.Id ORDER BY a.Position FOR JSON PATH) AS Attributes,
        (SELECT c.FromRecordAttribute AS fromRecordAttribute, c.ToDocumentAttribute AS toDocumentAttribute
           FROM doc.DocumentTypeCopyRule c WHERE c.DocumentTypeDefinitionId = t.Id ORDER BY c.Position FOR JSON PATH) AS CopyRules
        """;

    private const string AttributeColumns = """
        , Name, DataType, AppliesTo, Required, Searchable, ChoicesFrom,
        (SELECT c.Code AS code, c.Label AS label
           FROM doc.AttributeChoice c WHERE c.AttributeDefinitionId = t.Id ORDER BY c.Position FOR JSON PATH) AS Choices
        """;

    private const string WorkflowStageColumns =
        ", Name, DocumentType, StageOrder, Workflow, DaysAllowed, ApprovedByKind, ApprovedByValue, Marks";

    private const string RequirementRuleColumns =
        ", RecordKind, ExpectedDocumentType, Name, AssigneeKind, AssigneeValue, DueDays, OpensAfter";

    private const string ReminderRuleColumns = """
        , Name, WorkflowCode, StartsAtKind, StartsAtCode, EndsAtKind, EndsAtCode, EndsWhen, DaysAllowed, RepeatEveryDays, Channel, EscalateAfterDays,
        (SELECT r.Kind AS kind, r.Value AS value
           FROM doc.ReminderRuleRecipient r WHERE r.ReminderRuleDefinitionId = t.Id ORDER BY r.Position FOR JSON PATH) AS Recipients,
        (SELECT e.Kind AS kind, e.Value AS value
           FROM doc.ReminderRuleEscalationRecipient e WHERE e.ReminderRuleDefinitionId = t.Id ORDER BY e.Position FOR JSON PATH) AS EscalationRecipients
        """;

    /// <summary>Reads document type definitions.</summary>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="organizationId">The organization, or null for the platform's and the tenant's only.</param>
    /// <returns>The statement.</returns>
    public static RecordStatement DocumentTypes(Guid tenantId, Guid? organizationId) =>
        Rows("ReadDocumentTypeDefinitions", "doc.DocumentTypeDefinition", DocumentTypeColumns, tenantId, organizationId);

    /// <summary>Reads attribute definitions.</summary>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="organizationId">The organization, or null for the platform's and the tenant's only.</param>
    /// <returns>The statement.</returns>
    public static RecordStatement Attributes(Guid tenantId, Guid? organizationId) =>
        Rows("ReadAttributeDefinitions", "doc.AttributeDefinition", AttributeColumns, tenantId, organizationId);

    /// <summary>Reads record kind definitions.</summary>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="organizationId">The organization, or null for the platform's and the tenant's only.</param>
    /// <returns>The statement.</returns>
    public static RecordStatement RecordKinds(Guid tenantId, Guid? organizationId) =>
        Rows("ReadRecordKindDefinitions", "doc.RecordKindDefinition", ", Name", tenantId, organizationId);

    /// <summary>Reads workflow stage definitions.</summary>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="organizationId">The organization, or null for the platform's and the tenant's only.</param>
    /// <returns>The statement.</returns>
    public static RecordStatement WorkflowStages(Guid tenantId, Guid? organizationId) =>
        Rows("ReadWorkflowStageDefinitions", "doc.WorkflowStageDefinition", WorkflowStageColumns, tenantId, organizationId);

    public static RecordStatement Workflows(Guid tenantId, Guid? organizationId) =>
        Rows("ReadWorkflowDefinitions", "doc.WorkflowDefinition", ", Name, Description", tenantId, organizationId);

    public static RecordStatement ReminderRules(Guid tenantId, Guid? organizationId) =>
        Rows("ReadReminderRuleDefinitions", "doc.ReminderRuleDefinition", ReminderRuleColumns, tenantId, organizationId);

    /// <summary>Reads requirement rule definitions.</summary>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="organizationId">The organization, or null for the platform's and the tenant's only.</param>
    /// <returns>The statement.</returns>
    public static RecordStatement RequirementRules(Guid tenantId, Guid? organizationId) =>
        Rows("ReadRequirementRuleDefinitions", "doc.RequirementRuleDefinition", RequirementRuleColumns, tenantId, organizationId);

    /// <summary>Reads requirement status definitions.</summary>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="organizationId">The organization, or null for the platform's and the tenant's only.</param>
    /// <returns>The statement.</returns>
    public static RecordStatement RequirementStatuses(Guid tenantId, Guid? organizationId) =>
        Rows("ReadRequirementStatusDefinitions", "doc.RequirementStatusDefinition", ", Name", tenantId, organizationId);

    /// <summary>Reads requirement outcome definitions.</summary>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="organizationId">The organization, or null for the platform's and the tenant's only.</param>
    /// <returns>The statement.</returns>
    public static RecordStatement RequirementOutcomes(Guid tenantId, Guid? organizationId) =>
        Rows("ReadRequirementOutcomeDefinitions", "doc.RequirementOutcomeDefinition", ", Name", tenantId, organizationId);

    /// <summary>Reads link kind definitions.</summary>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="organizationId">The organization, or null for the platform's and the tenant's only.</param>
    /// <returns>The statement.</returns>
    public static RecordStatement LinkKinds(Guid tenantId, Guid? organizationId) =>
        Rows("ReadLinkKindDefinitions", "doc.LinkKindDefinition", ", Name", tenantId, organizationId);

    // The table and columns are this class's constants, never a caller's text.
    private static RecordStatement Rows(string name, string table, string columns, Guid tenantId, Guid? organizationId) => RecordStatement.Of(
        name,
        $"""
        SELECT Id, Code, TenantId, OrganizationId, Locked{columns}
          FROM {table} AS t
         WHERE (TenantId IS NULL AND OrganizationId IS NULL)
            OR (TenantId = @TenantId AND OrganizationId IS NULL)
            OR (@OrganizationId IS NOT NULL AND TenantId = @TenantId AND OrganizationId = @OrganizationId)
         ORDER BY Code, RowId;
        """,
        RecordStatement.Id("@TenantId", tenantId),
        RecordStatement.Id("@OrganizationId", organizationId));
}
