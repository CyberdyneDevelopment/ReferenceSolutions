using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;

namespace FdwReferenceScaffold.Tools.Vocabulary;

/// <summary>A file-backed kind with no authentication: it states none and needs no password.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(ScaffoldConnectionKinds), "Sqlite")]
public sealed class SqliteScaffoldConnectionKind : ScaffoldConnectionKindBase
{
    /// <summary>Initializes a new instance of the <see cref="SqliteScaffoldConnectionKind"/> class.</summary>
    public SqliteScaffoldConnectionKind()
        : base("Sqlite", 3, "A SQLite file. Asks only for the file path.")
    {
    }

    /// <inheritdoc/>
    public override IReadOnlyList<(string Value, string Description)> AuthenticationOptions { get; } = [];

    /// <inheritdoc/>
    public override bool RequiresSecret(string authenticationType) => false;
}
