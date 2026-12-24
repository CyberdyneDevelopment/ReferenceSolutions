using System.Diagnostics.CodeAnalysis;
using Fdw.Collections;
using Fdw.Collections.Attributes;

namespace FdwReferenceScaffold.Tools.Vocabulary;

/// <summary>The connection types the wizard offers (MsSql, PostgreSql, Sqlite, FileSystem), found by name.</summary>
[ExcludeFromCodeCoverage]
[TypeCollection(typeof(ScaffoldConnectionKindBase), typeof(IScaffoldConnectionKind), typeof(ScaffoldConnectionKinds))]
public abstract partial class ScaffoldConnectionKinds : TypeCollectionBase<ScaffoldConnectionKindBase, IScaffoldConnectionKind>
{
}
