using Fdw.Documents.Records.Abstractions.Definitions;

namespace FdwReferenceConnections.DocumentRecords.Rows;

/// <summary>A choice of an attribute, as a row of doc.AttributeChoice (FDW-9096).</summary>
/// <param name="Code">The choice's code.</param>
/// <param name="Label">The choice's label.</param>
internal sealed record AttributeChoiceValue(string Code, string Label) : IAttributeChoice;
