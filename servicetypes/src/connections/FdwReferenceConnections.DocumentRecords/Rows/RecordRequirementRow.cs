using System;
using Fdw.Documents.Records.Abstractions;
using Fdw.Results;
using Microsoft.Data.SqlClient;

namespace FdwReferenceConnections.DocumentRecords.Rows;

/// <summary>A row of doc.RecordRequirement (FDW-3731, FDW-9096).</summary>
internal sealed class RecordRequirementRow : IRecordRequirement
{
    /// <summary>Initializes a new instance of the <see cref="RecordRequirementRow"/> class.</summary>
    /// <param name="id">The Id.</param>
    /// <param name="recordId">The RecordId.</param>
    /// <param name="expectedDocumentType">The ExpectedDocumentType.</param>
    /// <param name="satisfiedBy">The document that satisfies it, or null.</param>
    /// <param name="ruleId">The requirement rule it came from, or null.</param>
    /// <param name="status">The Status.</param>
    /// <param name="dueDate">The date it is due, or null.</param>
    internal RecordRequirementRow(Guid id, Guid recordId, string expectedDocumentType, Guid? satisfiedBy, Guid? ruleId, string status, DateTimeOffset? dueDate)
    {
        Id = id;
        RecordId = recordId;
        ExpectedDocumentType = expectedDocumentType;
        SatisfiedBy = satisfiedBy;
        RuleId = ruleId;
        Status = status;
        DueDate = dueDate;
    }

    /// <inheritdoc/>
    public Guid Id { get; }

    /// <inheritdoc/>
    public Guid RecordId { get; }

    /// <inheritdoc/>
    public string ExpectedDocumentType { get; }

    /// <inheritdoc/>
    public Guid? SatisfiedBy { get; }

    /// <inheritdoc/>
    public Guid? RuleId { get; }

    /// <inheritdoc/>
    public string Status { get; }

    /// <inheritdoc/>
    public DateTimeOffset? DueDate { get; }

    /// <summary>Reads the row the reader is at.</summary>
    /// <param name="reader">The reader at a row.</param>
    /// <returns>The row.</returns>
    internal static IGenericResult<IRecordRequirement> From(SqlDataReader reader) =>
        GenericResult<IRecordRequirement>.Success(Read(reader));

    private static RecordRequirementRow Read(SqlDataReader reader) =>
        new(
            reader.GetGuid(reader.GetOrdinal("Id")),
            reader.GetGuid(reader.GetOrdinal("RecordId")),
            reader.GetString(reader.GetOrdinal("ExpectedDocumentType")),
            reader.GuidOrNull("SatisfiedBy"),
            reader.GuidOrNull("RuleId"),
            reader.GetString(reader.GetOrdinal("Status")),
            reader.DateTimeOffsetOrNull("DueDate"));
}
