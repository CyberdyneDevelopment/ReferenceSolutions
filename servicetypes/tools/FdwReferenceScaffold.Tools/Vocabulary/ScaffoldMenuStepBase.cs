using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;

namespace FdwReferenceScaffold.Tools.Vocabulary;

/// <summary>A menu item that runs one step of the wizard and is marked once visited.</summary>
[ExcludeFromCodeCoverage]
public abstract class ScaffoldMenuStepBase : ScaffoldMenuItemBase
{
    /// <summary>Initializes the step with its name, its place and the text it shows.</summary>
    /// <param name="name">The item's name.</param>
    /// <param name="order">Its place in the menu.</param>
    /// <param name="title">The text the menu shows for it.</param>
    protected ScaffoldMenuStepBase(string name, int order, string title)
        : base(name, order, title, isStep: true)
    {
    }

    /// <inheritdoc/>
    public sealed override Task<int?> Choose(ScaffoldMenuSession session)
    {
        Run(session);
        session.Visited.Add(Title);
        return Task.FromResult<int?>(null);
    }

    /// <summary>Runs the step.</summary>
    /// <param name="session">The menu's state.</param>
    protected abstract void Run(ScaffoldMenuSession session);
}
