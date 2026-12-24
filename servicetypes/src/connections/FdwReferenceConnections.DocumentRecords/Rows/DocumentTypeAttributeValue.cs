using Fdw.Documents.Records.Abstractions.Definitions;

namespace FdwReferenceConnections.DocumentRecords.Rows;

/// <summary>An attribute a document type carries, as a row of doc.DocumentTypeAttribute (FDW-9096).</summary>
/// <param name="AttributeCode">The attribute definition's code.</param>
/// <param name="Required">Whether a document of the type must state it.</param>
/// <param name="Searchable">Whether a document of the type can be found by it.</param>
internal sealed record DocumentTypeAttributeValue(string AttributeCode, bool Required, bool Searchable) : IDocumentTypeAttribute;
