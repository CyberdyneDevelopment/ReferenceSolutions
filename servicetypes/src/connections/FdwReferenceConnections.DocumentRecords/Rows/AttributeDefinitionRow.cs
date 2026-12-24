using System;
using System.Collections.Generic;
using Fdw.Documents.Records.Abstractions.Definitions;
using Fdw.Results;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;

namespace FdwReferenceConnections.DocumentRecords.Rows;

/// <summary>A row of doc.AttributeDefinition (FDW-3731, FDW-9096).</summary>
internal sealed class AttributeDefinitionRow : IAttributeDefinition
{
    /// <summary>Initializes a new instance of the <see cref="AttributeDefinitionRow"/> class.</summary>
    /// <param name="id">The Id.</param>
    /// <param name="code">The Code.</param>
    /// <param name="tenantId">The TenantId, null at the platform.</param>
    /// <param name="organizationId">The OrganizationId, null above an organization.</param>
    /// <param name="locked">Whether the level above may no longer define it again.</param>
    /// <param name="name">The Name.</param>
    /// <param name="dataType">The DataType.</param>
    /// <param name="appliesTo">What the attribute applies to.</param>
    /// <param name="required">Whether a value must be stated.</param>
    /// <param name="searchable">Whether a document can be found by it.</param>
    /// <param name="choices">The fixed choices, in position order.</param>
    /// <param name="choicesFrom">The code of the data set the choices come from, or null.</param>
    internal AttributeDefinitionRow(Guid id, string code, Guid? tenantId, Guid? organizationId, bool locked, string name, string dataType, string appliesTo, bool required, bool searchable, IReadOnlyList<IAttributeChoice> choices, string? choicesFrom)
    {
        Id = id;
        Code = code;
        TenantId = tenantId;
        OrganizationId = organizationId;
        Locked = locked;
        Name = name;
        DataType = dataType;
        AppliesTo = appliesTo;
        Required = required;
        Searchable = searchable;
        Choices = choices;
        ChoicesFrom = choicesFrom;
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
    public string DataType { get; }

    /// <inheritdoc/>
    public string AppliesTo { get; }

    /// <inheritdoc/>
    public bool Required { get; }

    /// <inheritdoc/>
    public bool Searchable { get; }

    /// <inheritdoc/>
    public IReadOnlyList<IAttributeChoice> Choices { get; }

    /// <inheritdoc/>
    public string? ChoicesFrom { get; }

    /// <summary>Reads the row the reader is at.</summary>
    /// <param name="reader">The reader at a row.</param>
    /// <param name="logger">The connection's logger.</param>
    /// <returns>The row, or the failure of a stored part that is not what its column says.</returns>
    internal static IGenericResult<IAttributeDefinition> From(SqlDataReader reader, ILogger logger)
    {
        var code = reader.GetString(reader.GetOrdinal("Code"));
        var choices = new DefinitionRowReader(logger, DefinitionKinds.Attribute, code).Items<AttributeChoiceValue>(reader.StringOrNull("Choices"), "Choices");
        if (choices.IsFailure)
            return choices.ToNewResult<IAttributeDefinition>();

        return GenericResult<IAttributeDefinition>.Success(new AttributeDefinitionRow(
            reader.GetGuid(reader.GetOrdinal("Id")),
            code,
            reader.IsDBNull(reader.GetOrdinal("TenantId")) ? null : reader.GetGuid(reader.GetOrdinal("TenantId")),
            reader.IsDBNull(reader.GetOrdinal("OrganizationId")) ? null : reader.GetGuid(reader.GetOrdinal("OrganizationId")),
            reader.GetBoolean(reader.GetOrdinal("Locked")),
            reader.GetString(reader.GetOrdinal("Name")),
            reader.GetString(reader.GetOrdinal("DataType")),
            reader.GetString(reader.GetOrdinal("AppliesTo")),
            reader.GetBoolean(reader.GetOrdinal("Required")),
            reader.GetBoolean(reader.GetOrdinal("Searchable")),
            [.. choices.Value ?? []],
            reader.StringOrNull("ChoicesFrom")));
    }
}
