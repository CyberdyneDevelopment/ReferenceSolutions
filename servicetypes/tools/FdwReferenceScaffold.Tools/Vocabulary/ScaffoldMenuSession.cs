using System.Collections.Generic;

namespace FdwReferenceScaffold.Tools.Vocabulary;

/// <summary>
/// What the wizard's home menu holds while it loops: the answers so far, the steps already visited and whether the template is installed.
/// It is public only so the public menu items (<see cref="IScaffoldMenuItem"/>) can name it; it has no public member and the menu makes it.
/// </summary>
public sealed class ScaffoldMenuSession
{
    internal ScaffoldMenuSession(WizardAnswers answers, HashSet<string> visited, bool templateReady)
    {
        Answers = answers;
        Visited = visited;
        TemplateReady = templateReady;
    }

    internal WizardAnswers Answers { get; }

    internal HashSet<string> Visited { get; }

    internal bool TemplateReady { get; }
}
