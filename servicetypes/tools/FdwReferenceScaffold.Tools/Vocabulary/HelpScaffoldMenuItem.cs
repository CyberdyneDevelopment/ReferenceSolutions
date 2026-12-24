using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;

namespace FdwReferenceScaffold.Tools.Vocabulary;

/// <summary>Shows the help.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(ScaffoldMenuItems), "Help")]
public sealed class HelpScaffoldMenuItem : ScaffoldMenuItemBase
{
    /// <summary>Initializes a new instance of the <see cref="HelpScaffoldMenuItem"/> class.</summary>
    public HelpScaffoldMenuItem()
        : base("Help", 7, MainMenu.HelpItem, isStep: false)
    {
    }

    /// <inheritdoc/>
    public override Task<int?> Choose(ScaffoldMenuSession session) => Task.FromResult(MainMenu.ShowHelp());
}
