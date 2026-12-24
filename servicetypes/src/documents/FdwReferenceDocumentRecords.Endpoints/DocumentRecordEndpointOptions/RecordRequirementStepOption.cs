using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;

namespace FdwReferenceDocumentRecords.Endpoints.DocumentRecordEndpointOptions;

/// <summary>The RecordRequirementStep endpoint.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(DocumentRecordEndpoints), "RecordRequirementStep")]
public class RecordRequirementStepOption : DocumentRecordEndpointBase<RecordRequirementStepEndpoint>
{
}
