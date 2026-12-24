using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;
using Fdw.Collections;
using Fdw.Collections.Attributes;

namespace FdwReferenceScaffold.Tools.Vocabulary;

/// <summary>The type the wizard's menu item collection is built on.</summary>
[ExcludeFromCodeCoverage]
public abstract class ScaffoldMenuItemBase : TypeOptionBase<ScaffoldMenuItemBase>, IScaffoldMenuItem
{
    /// <summary>Initializes the item with its name, its place, the text it shows and whether it is a step.</summary>
    /// <param name="name">The item's name.</param>
    /// <param name="order">Its place in the menu.</param>
    /// <param name="title">The text the menu shows for it.</param>
    /// <param name="isStep">Whether it is a step that is marked once visited.</param>
    protected ScaffoldMenuItemBase(string name, int order, string title, bool isStep)
        : base(name)
    {
        Order = order;
        Title = title;
        IsStep = isStep;
    }

    /// <inheritdoc/>
    public int Order { get; }

    /// <inheritdoc/>
    [TypeLookup("ByTitle")]
    public string Title { get; }

    /// <inheritdoc/>
    public bool IsStep { get; }

    /// <inheritdoc/>
    public abstract Task<int?> Choose(ScaffoldMenuSession session);
}
