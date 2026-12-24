using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FdwReferenceScaffold.Tools.Vocabulary;
using FdwReferenceScaffold.Tools.Steps;
using Spectre.Console;

namespace FdwReferenceScaffold.Tools;

/// <summary>
/// The wizard's home screen: a looping menu over each fdw-ref-api-host decision group, plus
/// Review &amp; Generate. Re-entering a step keeps whatever was already answered as its default.
/// </summary>
internal static class MainMenu
{
    internal const string ProjectItem = "Project (name, output directory)";
    internal const string ConnectionItem = "Platform Configuration connection (ConfigurationDb, authentication, secrets)";
    internal const string OtherConnectionsItem = "Other connections (additional DataStores)";
    internal const string HostItem = "Host configuration (secret manager, ServerConfiguration root)";
    internal const string ConfigurationItem = "Current configuration (walk the full tree)";
    internal const string ReviewItem = "Review and generate";
    internal const string HelpItem = "Help";
    internal const string QuitItem = "Quit without generating";

    public static async Task<int> Run()
    {
        var answers = new WizardAnswers();
        var visited = new HashSet<string>(StringComparer.Ordinal);

        // Checked (and installed if missing) once, right at startup rather than only when you
        // hit Generate -- dotnet tool install and dotnet new install are separate SDK subsystems
        // with no hook between them, so this is as close to "one install gets you ready to go" as
        // is actually achievable. A failure here doesn't block the menu (you can still walk the
        // configuration offline); Review & Generate reports it again using this cached result
        // instead of retrying a doomed install.
        var (templateReady, printed) = await TemplatePreflight.EnsureInstalled().ConfigureAwait(false);
        if (printed)
        {
            AnsiConsole.WriteLine();
            PauseForEnter();
        }

        while (true)
        {
            RenderHeader(answers);

            var items = ScaffoldMenuItems.All()
                .Where(item => !ReferenceEquals(item, ScaffoldMenuItems.NotFound))
                .OrderBy(item => item.Order)
                .ToList();

            var prompt = new SelectionPrompt<string>()
                .Title(ReferenceTheme.Markup("What do you want to configure?"))
                .HighlightStyle(ReferenceTheme.Selected)
                .PageSize(14)
                .AddChoices(items.Select(item => item.IsStep ? Mark(item.Title, visited) : item.Title));

            var choice = Strip(AnsiConsole.Prompt(prompt));
            AnsiConsole.WriteLine();

            var chosen = ScaffoldMenuItems.ByTitle(choice);
            if (ReferenceEquals(chosen, ScaffoldMenuItems.NotFound))
            {
                throw new InvalidOperationException($"The menu offered no choice titled '{choice}'.");
            }

            var exitCode = await chosen.Choose(new ScaffoldMenuSession(answers, visited, templateReady)).ConfigureAwait(false);
            if (exitCode.HasValue)
            {
                return exitCode.Value;
            }

            AnsiConsole.WriteLine();
        }
    }

    internal static async Task<int?> ReviewAndMaybeGenerate(WizardAnswers answers, bool templateReady)
    {
        if (string.IsNullOrWhiteSpace(answers.Name))
        {
            AnsiConsole.MarkupLine(ReferenceTheme.DangerMarkup($"Set a project name under '{ProjectItem}' first."));
            PauseForEnter();
            return null;
        }

        if (!templateReady)
        {
            AnsiConsole.MarkupLine(ReferenceTheme.DangerMarkup("The fdw-ref-api-host template still isn't installed -- see the message at startup for why, fix it, then restart fdw-ref-scaffold."));
            PauseForEnter();
            return null;
        }

        ReviewStep.Render(answers);

        if (!Prompts.Confirm("Generate now?", true))
        {
            return null;
        }

        var args = TemplateArgumentBuilder.Build(answers);
        AnsiConsole.WriteLine();
        var exitCode = await TemplateRunner.Run(args).ConfigureAwait(false);

        if (exitCode == 0)
        {
            AnsiConsole.MarkupLine(ReferenceTheme.AccentMarkup("Generated successfully."));
            AnsiConsole.WriteLine();
            await PostGenerationIntrospection.Run(answers).ConfigureAwait(false);
        }
        else
        {
            AnsiConsole.MarkupLine(ReferenceTheme.DangerMarkup($"dotnet new exited with code {exitCode}."));
        }

        return exitCode;
    }

    private const string DoneSuffix = " ✓";

    private static string Mark(string item, ICollection<string> visited) =>
        visited.Contains(item) ? item + DoneSuffix : item;

    private static string Strip(string item) =>
        item.EndsWith(DoneSuffix, StringComparison.Ordinal) ? item[..^DoneSuffix.Length] : item;

    private static void RenderHeader(WizardAnswers answers)
    {
        AnsiConsole.Clear();
        AnsiConsole.Write(new FigletText("reference") { Color = ReferenceTheme.Brand });
        AnsiConsole.MarkupLine(ReferenceTheme.AccentMarkup("scaffold — interactive wizard for `dotnet new fdw-ref-api-host`."));
        AnsiConsole.WriteLine();
        AnsiConsole.Write(StatusPanel.Build(answers));
        AnsiConsole.WriteLine();
    }

    // The configuration tree, then the menu goes on.
    internal static int? ShowConfiguration(WizardAnswers answers)
    {
        AnsiConsole.Write(ConfigurationTree.Build(answers));
        AnsiConsole.WriteLine();
        PauseForEnter();
        return null;
    }

    // The help text, then the menu goes on.
    internal static int? ShowHelp()
    {
        HelpText.Show();
        return null;
    }

    private static void PauseForEnter()
    {
        AnsiConsole.MarkupLine("[grey]Press Enter to continue...[/]");
        Console.ReadLine();
    }
}
