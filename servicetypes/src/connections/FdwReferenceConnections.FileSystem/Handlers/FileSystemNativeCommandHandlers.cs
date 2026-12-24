using System.Diagnostics.CodeAnalysis;
using Fdw.Collections;
using Fdw.Collections.Attributes;

namespace FdwReferenceConnections.FileSystem.Handlers;

/// <summary>The native command handlers of the FileSystem connection, one for each native command type, found by the command's own type name.</summary>
[ExcludeFromCodeCoverage]
[TypeCollection(typeof(FileSystemNativeCommandHandlerBase), typeof(IFileSystemNativeCommandHandler), typeof(FileSystemNativeCommandHandlers))]
public abstract partial class FileSystemNativeCommandHandlers : TypeCollectionBase<FileSystemNativeCommandHandlerBase, IFileSystemNativeCommandHandler>
{
}
