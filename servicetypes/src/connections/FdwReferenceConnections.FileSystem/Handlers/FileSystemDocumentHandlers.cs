using System.Diagnostics.CodeAnalysis;
using Fdw.Abstractions;
using Fdw.Collections;
using Fdw.Collections.Attributes;

namespace FdwReferenceConnections.FileSystem.Handlers;

/// <summary>The document command handlers of the FileSystem connection, one for each command type, found by the command's own type name.</summary>
[ExcludeFromCodeCoverage]
[TypeCollection(typeof(FileSystemDocumentHandlerBase), typeof(IFileSystemDocumentHandler), typeof(FileSystemDocumentHandlers))]
public abstract partial class FileSystemDocumentHandlers : TypeCollectionBase<FileSystemDocumentHandlerBase, IFileSystemDocumentHandler>
{
}
