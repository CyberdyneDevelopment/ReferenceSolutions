using System.Diagnostics.CodeAnalysis;
using Fdw.Collections;
using Fdw.Collections.Attributes;

namespace FdwReferenceConnections.DocumentRecords.Writers;

/// <summary>The kinds of document definition this connection stores, each with its writer (FDW-9096).</summary>
[ExcludeFromCodeCoverage]
[TypeCollection(typeof(DocumentDefinitionWriterBase), typeof(IDocumentDefinitionWriter), typeof(DocumentDefinitionWriters))]
public abstract partial class DocumentDefinitionWriters : TypeCollectionBase<DocumentDefinitionWriterBase, IDocumentDefinitionWriter>
{
}
