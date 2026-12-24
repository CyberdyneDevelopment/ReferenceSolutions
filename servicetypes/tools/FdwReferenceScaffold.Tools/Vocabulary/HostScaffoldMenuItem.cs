using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using FdwReferenceScaffold.Tools.Steps;

namespace FdwReferenceScaffold.Tools.Vocabulary;

/// <summary>The Host step of the wizard.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(ScaffoldMenuItems), "Host")]
public sealed class HostScaffoldMenuItem : ScaffoldMenuStepBase
{
    /// <summary>Initializes a new instance of the <see cref="HostScaffoldMenuItem"/> class.</summary>
    public HostScaffoldMenuItem()
        : base("Host", 4, MainMenu.HostItem)
    {
    }

    /// <inheritdoc/>
    protected override void Run(ScaffoldMenuSession session) => HostStep.Run(session.Answers);
}
