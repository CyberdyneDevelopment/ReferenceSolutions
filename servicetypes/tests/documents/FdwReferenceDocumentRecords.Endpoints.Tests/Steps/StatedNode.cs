using Fdw.Documents.Records.Abstractions;

namespace FdwReferenceDocumentRecords.Endpoints.Tests.Steps;

/// <summary>A record node a scenario states, which a requirement is held on.</summary>
/// <param name="Id">The node's Id.</param>
/// <param name="OrganizationId">The organization it belongs to.</param>
/// <param name="Kind">The node's kind.</param>
/// <param name="ParentId">Its parent, if one.</param>
/// <param name="Name">Its name.</param>
internal sealed record StatedNode(Guid Id, Guid OrganizationId, string Kind, Guid? ParentId, string Name) : IRecordNode;
