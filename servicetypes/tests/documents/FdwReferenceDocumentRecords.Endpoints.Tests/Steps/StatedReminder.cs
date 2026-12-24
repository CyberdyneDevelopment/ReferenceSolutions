using Fdw.Documents.Records.Abstractions;

namespace FdwReferenceDocumentRecords.Endpoints.Tests.Steps;

/// <summary>A reminder a scenario states was sent.</summary>
/// <param name="Id">The reminder's Id.</param>
/// <param name="RequirementId">The requirement it was sent for, if one.</param>
/// <param name="DocumentId">The document it was sent for, if one.</param>
/// <param name="RuleName">The rule that sent it, here its text.</param>
/// <param name="Recipients">Who it was sent to.</param>
/// <param name="SentAt">When it was sent.</param>
internal sealed record StatedReminder(
    Guid Id, Guid? RequirementId, Guid? DocumentId, string RuleName, IReadOnlyList<string> Recipients, DateTimeOffset SentAt) : IReminderEntry
{
    /// <inheritdoc />
    public Guid? RuleId => null;

    /// <inheritdoc />
    public string Level => "Notice";

    /// <inheritdoc />
    public string Channel => "Email";

    /// <inheritdoc />
    public bool Delivered => true;

    /// <inheritdoc />
    public string? Note => null;
}
