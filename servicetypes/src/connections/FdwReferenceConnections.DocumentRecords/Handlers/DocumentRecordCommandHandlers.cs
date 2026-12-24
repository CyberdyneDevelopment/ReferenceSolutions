using System.Diagnostics.CodeAnalysis;
using Fdw.Abstractions;
using Fdw.Collections;
using Fdw.Collections.Attributes;

namespace FdwReferenceConnections.DocumentRecords.Handlers;

/// <summary>
/// The document record command handlers of the SQL Server connection, one for each command type of <c>DocumentRecordCommands</c>, found by
/// the command's own type name.
/// </summary>
[ExcludeFromCodeCoverage]
[TypeCollection(typeof(DocumentRecordCommandHandlerBase), typeof(IDocumentRecordCommandHandler), typeof(DocumentRecordCommandHandlers))]
public abstract partial class DocumentRecordCommandHandlers : TypeCollectionBase<DocumentRecordCommandHandlerBase, IDocumentRecordCommandHandler>
{
}
