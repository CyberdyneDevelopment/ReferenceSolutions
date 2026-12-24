using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using FdwReferenceScaffold.Tools.Steps;

namespace FdwReferenceScaffold.Tools.Vocabulary;

/// <summary>The OtherConnections step of the wizard.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(ScaffoldMenuItems), "OtherConnections")]
public sealed class OtherConnectionsScaffoldMenuItem : ScaffoldMenuStepBase
{
    /// <summary>Initializes a new instance of the <see cref="OtherConnectionsScaffoldMenuItem"/> class.</summary>
    public OtherConnectionsScaffoldMenuItem()
        : base("OtherConnections", 3, MainMenu.OtherConnectionsItem)
    {
    }

    /// <inheritdoc/>
    protected override void Run(ScaffoldMenuSession session) => OtherConnectionsStep.Run(session.Answers);
}
