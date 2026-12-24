using Fdw.Documents.Records.Abstractions;

namespace FdwReferenceDocumentRecords.Endpoints.Tests.Steps;

/// <summary>A step recorded against a requirement.</summary>
/// <param name="Id">The step's Id.</param>
/// <param name="RequirementId">The requirement it was recorded against.</param>
/// <param name="Outcome">What happened.</param>
/// <param name="At">When.</param>
/// <param name="By">Who, by name.</param>
/// <param name="ByUserId">Who, by Id.</param>
/// <param name="Comment">What was said.</param>
internal sealed record StatedStep(Guid Id, Guid RequirementId, string Outcome, DateTimeOffset At, string By, Guid? ByUserId, string? Comment) : IRequirementEvent;
