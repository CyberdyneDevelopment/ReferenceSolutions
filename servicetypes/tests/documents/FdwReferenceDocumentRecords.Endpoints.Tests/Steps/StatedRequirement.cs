using Fdw.Documents.Records.Abstractions;

namespace FdwReferenceDocumentRecords.Endpoints.Tests.Steps;

/// <summary>A requirement a scenario states: a name, the status it is in and the Ids it is held under.</summary>
/// <param name="Id">The requirement's Id.</param>
/// <param name="RecordId">The record it is about.</param>
/// <param name="ExpectedDocumentType">The kind of document it asks for, here its name.</param>
/// <param name="Status">The status it is in.</param>
internal sealed record StatedRequirement(Guid Id, Guid RecordId, string ExpectedDocumentType, string Status) : IRecordRequirement
{
    /// <inheritdoc />
    public Guid? SatisfiedBy => null;

    /// <inheritdoc />
    public Guid? RuleId => null;

    /// <inheritdoc />
    public DateTimeOffset? DueDate => null;
}
