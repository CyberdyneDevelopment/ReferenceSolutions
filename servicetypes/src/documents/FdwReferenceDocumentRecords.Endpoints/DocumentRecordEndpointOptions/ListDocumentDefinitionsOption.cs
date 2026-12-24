using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;

namespace FdwReferenceDocumentRecords.Endpoints.DocumentRecordEndpointOptions;

/// <summary>The ListDocumentDefinitions endpoint.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(DocumentRecordEndpoints), "ListDocumentDefinitions")]
public class ListDocumentDefinitionsOption : DocumentRecordEndpointBase<ListDocumentDefinitionsEndpoint>
{
}
