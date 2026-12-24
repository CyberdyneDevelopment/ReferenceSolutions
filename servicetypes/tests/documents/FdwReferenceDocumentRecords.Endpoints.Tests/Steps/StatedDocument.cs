using Fdw.Documents.Records.Abstractions;

namespace FdwReferenceDocumentRecords.Endpoints.Tests.Steps;

/// <summary>A document record a scenario states, which a reminder is sent about.</summary>
/// <param name="Id">The document's Id.</param>
/// <param name="OrganizationId">The organization it belongs to.</param>
/// <param name="DocumentType">Its type.</param>
/// <param name="Title">Its title.</param>
/// <param name="State">The stage it is in.</param>
/// <param name="EffectiveDate">When it takes effect, if stated.</param>
/// <param name="UploadedAt">When it was uploaded.</param>
/// <param name="RecordId">The record node it is attached to, if one.</param>
internal sealed record StatedDocument(
    Guid Id, Guid OrganizationId, string DocumentType, string Title, string State, DateTimeOffset? EffectiveDate, DateTimeOffset UploadedAt, Guid? RecordId) : IDocumentRecord;
