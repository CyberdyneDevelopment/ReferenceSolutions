using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Match = System.Text.RegularExpressions.Match;

namespace FdwReferenceAskedPermissions.Tests;

/// <summary>FDW-10949: every domain provider is limited to the tenant of a system context, or gives the reason it is not.</summary>
[Trait("Priority", "P0")]
[Trait("Category", "DataIntegrity")]
public sealed partial class TenantLimitDeclaredTests
{
    [Fact]
    public void EveryDomainProviderIsLimitedToTheTenantOrGivesTheReasonItIsNot()
    {
        var root = SourceRoot();
        var providers = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(file => !Path.GetRelativePath(root, file).Split(Path.DirectorySeparatorChar).Any(folder => folder is "obj" or "bin"))
            .SelectMany(file => Provider().Matches(File.ReadAllText(file).ReplaceLineEndings("\n")))
            .ToList();

        providers.ShouldNotBeEmpty("the domain providers were not found; the pattern of this test must be updated");
        providers.Where(provider => Limited(provider) == GivesAReason(provider)).Select(provider => provider.Groups["name"].Value).ShouldBeEmpty(
            "each of these providers must have exactly one of: IConfigurationTableCarriesTenant when its table has a TenantId column, "
            + "[NotLimitedToTenant(\"reason\")] when it has none or reaches further");
    }

    private static bool Limited(Match provider)
        => provider.Groups["interfaces"].Value.Contains("IConfigurationTableCarriesTenant", StringComparison.Ordinal);

    private static bool GivesAReason(Match provider) => Reason().IsMatch(provider.Groups["attributes"].Value);

    [GeneratedRegex(
        @"(?<attributes>(?:^[ \t]*\[[^\n]*\][ \t]*\n)*)^[^\n/]*\bclass\s+(?<name>\w+)[^{;]*?:\s*DomainConfigurationProviderBase<[^>]+>(?<interfaces>[^{;]*)",
        RegexOptions.Multiline | RegexOptions.ExplicitCapture)]
    private static partial Regex Provider();

    [GeneratedRegex(@"\[NotLimitedToTenant\(""[^""]+""\)\]")]
    private static partial Regex Reason();

    private static string SourceRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Directory.Build.props")) && Directory.Exists(Path.Combine(directory.FullName, "src")))
                return Path.Combine(directory.FullName, "src");
        }

        throw new DirectoryNotFoundException("The source folder, beside Directory.Build.props, was not found above the test output folder.");
    }
}
