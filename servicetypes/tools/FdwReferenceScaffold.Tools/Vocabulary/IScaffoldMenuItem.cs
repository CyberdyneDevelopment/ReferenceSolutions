using System.Threading.Tasks;
using Fdw.Collections;
using Fdw.Collections.Attributes;

namespace FdwReferenceScaffold.Tools.Vocabulary;

/// <summary>One choice of the wizard's home menu and what choosing it does.</summary>
public interface IScaffoldMenuItem : ITypeOption<int, IScaffoldMenuItem>
{
    /// <summary>Gets the place of the item in the menu.</summary>
    int Order { get; }

    /// <summary>Gets the text the menu shows for the item; the choice the person makes is found by it.</summary>
    [TypeLookup("ByTitle")]
    string Title { get; }

    /// <summary>Gets a value saying whether the item is a step that is marked once it was visited.</summary>
    bool IsStep { get; }

    /// <summary>Does what the item says.</summary>
    /// <param name="session">The menu's state.</param>
    /// <returns>The exit code when the menu ends, or null when it goes on.</returns>
    Task<int?> Choose(ScaffoldMenuSession session);
}
