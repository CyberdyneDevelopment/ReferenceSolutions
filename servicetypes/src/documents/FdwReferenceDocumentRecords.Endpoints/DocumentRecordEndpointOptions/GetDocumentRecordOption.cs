using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;

namespace FdwReferenceDocumentRecords.Endpoints.DocumentRecordEndpointOptions;

/// <summary>The GetDocumentRecord endpoint.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(DocumentRecordEndpoints), "GetDocumentRecord")]
public class GetDocumentRecordOption : DocumentRecordEndpointBase<GetDocumentRecordEndpoint>
{
}
