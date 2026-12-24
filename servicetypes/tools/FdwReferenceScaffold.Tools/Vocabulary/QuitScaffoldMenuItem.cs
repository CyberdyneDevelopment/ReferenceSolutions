using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;

namespace FdwReferenceScaffold.Tools.Vocabulary;

/// <summary>Quits without generating.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(ScaffoldMenuItems), "Quit")]
public sealed class QuitScaffoldMenuItem : ScaffoldMenuItemBase
{
    /// <summary>Initializes a new instance of the <see cref="QuitScaffoldMenuItem"/> class.</summary>
    public QuitScaffoldMenuItem()
        : base("Quit", 8, MainMenu.QuitItem, isStep: false)
    {
    }

    /// <inheritdoc/>
    public override Task<int?> Choose(ScaffoldMenuSession session) => Task.FromResult<int?>(0);
}
