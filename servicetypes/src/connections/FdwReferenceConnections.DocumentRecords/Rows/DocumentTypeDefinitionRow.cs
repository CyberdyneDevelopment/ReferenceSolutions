using System;
using System.Collections.Generic;
using Fdw.Documents.Records.Abstractions.Definitions;
using Fdw.Results;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;

namespace FdwReferenceConnections.DocumentRecords.Rows;

/// <summary>A row of doc.DocumentTypeDefinition (FDW-3731, FDW-9096).</summary>
internal sealed class DocumentTypeDefinitionRow : IDocumentTypeDefinition
{
    /// <summary>Initializes a new instance of the <see cref="DocumentTypeDefinitionRow"/> class.</summary>
    /// <param name="id">The Id.</param>
    /// <param name="code">The Code.</param>
    /// <param name="tenantId">The TenantId, null at the platform.</param>
    /// <param name="organizationId">The OrganizationId, null above an organization.</param>
    /// <param name="locked">Whether the level above may no longer define it again.</param>
    /// <param name="name">The Name.</param>
    /// <param name="description">The Description, or null.</param>
    /// <param name="attributes">The attributes a document of the type carries, in position order.</param>
    /// <param name="workflow">The code of the workflow, or null.</param>
    /// <param name="custodian">Who keeps the documents, or null.</param>
    /// <param name="classification">The Classification, or null.</param>
    /// <param name="hideAfterRecordedDays">The days after recording a document is hidden, or null.</param>
    /// <param name="purgeAfterHiddenDays">The days after hiding a document is purged, or null.</param>
    /// <param name="copyRules">The rules copying a record attribute onto a document, in position order.</param>
    /// <param name="settingsJson">The application's own settings, or null.</param>
    internal DocumentTypeDefinitionRow(Guid id, string code, Guid? tenantId, Guid? organizationId, bool locked, string name, string? description, IReadOnlyList<IDocumentTypeAttribute> attributes, string? workflow, IDefinitionPrincipal? custodian, string? classification, int? hideAfterRecordedDays, int? purgeAfterHiddenDays, IReadOnlyList<IDocumentTypeCopyRule> copyRules, string? settingsJson)
    {
        Id = id;
        Code = code;
        TenantId = tenantId;
        OrganizationId = organizationId;
        Locked = locked;
        Name = name;
        Description = description;
        Attributes = attributes;
        Workflow = workflow;
        Custodian = custodian;
        Classification = classification;
        HideAfterRecordedDays = hideAfterRecordedDays;
        PurgeAfterHiddenDays = purgeAfterHiddenDays;
        CopyRules = copyRules;
        SettingsJson = settingsJson;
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

    /// <inheritdoc/>
    public IReadOnlyList<IDocumentTypeAttribute> Attributes { get; }

    /// <inheritdoc/>
    public string? Workflow { get; }

    /// <inheritdoc/>
    public IDefinitionPrincipal? Custodian { get; }

    /// <inheritdoc/>
    public string? Classification { get; }

    /// <inheritdoc/>
    public int? HideAfterRecordedDays { get; }

    /// <inheritdoc/>
    public int? PurgeAfterHiddenDays { get; }

    /// <inheritdoc/>
    public IReadOnlyList<IDocumentTypeCopyRule> CopyRules { get; }

    /// <inheritdoc/>
    public string? SettingsJson { get; }

    /// <summary>Reads the row the reader is at.</summary>
    /// <param name="reader">The reader at a row.</param>
    /// <param name="logger">The connection's logger.</param>
    /// <returns>The row, or the failure of a stored part that is not what its column says.</returns>
    internal static IGenericResult<IDocumentTypeDefinition> From(SqlDataReader reader, ILogger logger)
    {
        var code = reader.GetString(reader.GetOrdinal("Code"));
        var stored = new DefinitionRowReader(logger, DefinitionKinds.DocumentType, code);
        var custodian = stored.Principal(reader.StringOrNull("CustodianKind"), reader.StringOrNull("CustodianValue"), "Custodian");
        if (custodian.IsFailure)
            return custodian.ToNewResult<IDocumentTypeDefinition>();

        var attributes = stored.Items<DocumentTypeAttributeValue>(reader.StringOrNull("Attributes"), "Attributes");
        if (attributes.IsFailure)
            return attributes.ToNewResult<IDocumentTypeDefinition>();

        var copyRules = stored.Items<DocumentTypeCopyRuleValue>(reader.StringOrNull("CopyRules"), "CopyRules");
        if (copyRules.IsFailure)
            return copyRules.ToNewResult<IDocumentTypeDefinition>();

        return GenericResult<IDocumentTypeDefinition>.Success(new DocumentTypeDefinitionRow(
            reader.GetGuid(reader.GetOrdinal("Id")),
            code,
            reader.IsDBNull(reader.GetOrdinal("TenantId")) ? null : reader.GetGuid(reader.GetOrdinal("TenantId")),
            reader.IsDBNull(reader.GetOrdinal("OrganizationId")) ? null : reader.GetGuid(reader.GetOrdinal("OrganizationId")),
            reader.GetBoolean(reader.GetOrdinal("Locked")),
            reader.GetString(reader.GetOrdinal("Name")),
            reader.StringOrNull("Description"),
            [.. attributes.Value ?? []],
            reader.StringOrNull("Workflow"),
            custodian.Value,
            reader.StringOrNull("Classification"),
            reader.IntOrNull("HideAfterRecordedDays"),
            reader.IntOrNull("PurgeAfterHiddenDays"),
            [.. copyRules.Value ?? []],
            reader.StringOrNull("SettingsJson")));
    }
}
