using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;

namespace FdwReferenceScaffold.Tools.Vocabulary;

/// <summary>Walks the full configuration tree.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(ScaffoldMenuItems), "Configuration")]
public sealed class ConfigurationScaffoldMenuItem : ScaffoldMenuItemBase
{
    /// <summary>Initializes a new instance of the <see cref="ConfigurationScaffoldMenuItem"/> class.</summary>
    public ConfigurationScaffoldMenuItem()
        : base("Configuration", 5, MainMenu.ConfigurationItem, isStep: false)
    {
    }

    /// <inheritdoc/>
    public override Task<int?> Choose(ScaffoldMenuSession session) => Task.FromResult(MainMenu.ShowConfiguration(session.Answers));
}
