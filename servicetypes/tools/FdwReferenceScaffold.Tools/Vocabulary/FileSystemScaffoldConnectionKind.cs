using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;

namespace FdwReferenceScaffold.Tools.Vocabulary;

/// <summary>A file-backed kind with no authentication: it states none and needs no password.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(ScaffoldConnectionKinds), "FileSystem")]
public sealed class FileSystemScaffoldConnectionKind : ScaffoldConnectionKindBase
{
    /// <summary>Initializes a new instance of the <see cref="FileSystemScaffoldConnectionKind"/> class.</summary>
    public FileSystemScaffoldConnectionKind()
        : base("FileSystem", 4, "Configuration held as files on disk. Asks only for the directory path.")
    {
    }

    /// <inheritdoc/>
    public override IReadOnlyList<(string Value, string Description)> AuthenticationOptions { get; } = [];

    /// <inheritdoc/>
    public override bool RequiresSecret(string authenticationType) => false;
}
