using System.Diagnostics.CodeAnalysis;
using Fdw.Collections;
using Fdw.Collections.Attributes;

namespace FdwReferenceScaffold.Tools.Vocabulary;

/// <summary>The choices of the wizard's home menu, shown by their order and found by the text they show (<c>ByTitle</c>).</summary>
[ExcludeFromCodeCoverage]
[TypeCollection(typeof(ScaffoldMenuItemBase), typeof(IScaffoldMenuItem), typeof(ScaffoldMenuItems))]
public abstract partial class ScaffoldMenuItems : TypeCollectionBase<ScaffoldMenuItemBase, IScaffoldMenuItem>
{
}
