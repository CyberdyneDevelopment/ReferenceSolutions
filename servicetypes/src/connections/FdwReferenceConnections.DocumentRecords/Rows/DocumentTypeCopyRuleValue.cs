using Fdw.Documents.Records.Abstractions.Definitions;

namespace FdwReferenceConnections.DocumentRecords.Rows;

/// <summary>A rule copying a record attribute onto a document of the type, as a row of doc.DocumentTypeCopyRule (FDW-9096).</summary>
/// <param name="FromRecordAttribute">The record attribute's code.</param>
/// <param name="ToDocumentAttribute">The document attribute's code.</param>
internal sealed record DocumentTypeCopyRuleValue(string FromRecordAttribute, string ToDocumentAttribute) : IDocumentTypeCopyRule;
