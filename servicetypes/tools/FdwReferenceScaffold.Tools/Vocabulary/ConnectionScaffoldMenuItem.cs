using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using FdwReferenceScaffold.Tools.Steps;

namespace FdwReferenceScaffold.Tools.Vocabulary;

/// <summary>The Connection step of the wizard.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(ScaffoldMenuItems), "Connection")]
public sealed class ConnectionScaffoldMenuItem : ScaffoldMenuStepBase
{
    /// <summary>Initializes a new instance of the <see cref="ConnectionScaffoldMenuItem"/> class.</summary>
    public ConnectionScaffoldMenuItem()
        : base("Connection", 2, MainMenu.ConnectionItem)
    {
    }

    /// <inheritdoc/>
    protected override void Run(ScaffoldMenuSession session) => ConnectionStep.Run(session.Answers);
}
