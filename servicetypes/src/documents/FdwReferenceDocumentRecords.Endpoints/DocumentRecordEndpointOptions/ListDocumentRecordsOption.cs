using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;

namespace FdwReferenceDocumentRecords.Endpoints.DocumentRecordEndpointOptions;

/// <summary>The ListDocumentRecords endpoint.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(DocumentRecordEndpoints), "ListDocumentRecords")]
public class ListDocumentRecordsOption : DocumentRecordEndpointBase<ListDocumentRecordsEndpoint>
{
}
