using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using FdwReferenceScaffold.Tools.Steps;

namespace FdwReferenceScaffold.Tools.Vocabulary;

/// <summary>The Project step of the wizard.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(ScaffoldMenuItems), "Project")]
public sealed class ProjectScaffoldMenuItem : ScaffoldMenuStepBase
{
    /// <summary>Initializes a new instance of the <see cref="ProjectScaffoldMenuItem"/> class.</summary>
    public ProjectScaffoldMenuItem()
        : base("Project", 1, MainMenu.ProjectItem)
    {
    }

    /// <inheritdoc/>
    protected override void Run(ScaffoldMenuSession session) => ProjectStep.Run(session.Answers);
}
