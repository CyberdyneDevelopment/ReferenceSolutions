using System.Text.RegularExpressions;

namespace FdwReferenceEndpointOptions.Tests;

/// <summary>
/// Every test host under <c>public/tests</c> starts FastEndpoints through <c>FastEndpointsTestHost.Serve</c> (FDW-9844). FastEndpoints keeps its endpoint options in
/// process-wide statics and <c>UseFastEndpoints(c =&gt; ...)</c> changes only what its action sets, so a host that calls it directly runs with whatever route prefix or
/// endpoint checks the previous host in the process left: FdwReferenceEtl.Endpoints.Tests answered 403 AUTHTARGET-101007 in one round and 404 in another for one
/// commit, as xunit ran its classes in another order. <c>Serve</c> sets each endpoint option a test host sets, so this check reads the test sources and refuses a
/// direct call anywhere else. A call inside <c>Should.Throw</c> asserts that FastEndpoints itself refuses a host; it starts nothing and is not counted.
/// </summary>
[Trait("Category", "Api")]
public sealed partial class EveryTestHostStatesItsEndpointOptionsTests
{
    [Fact]
    [Trait("Priority", "P0")]
    public void NoTestSourceStartsFastEndpointsOutsideTheSharedTestHost()
    {
        var tests = Path.Combine(PublicFolder(), "tests");
        var shared = Path.Combine(tests, "Shared", "FastEndpointsTestHost.cs");
        File.Exists(shared).ShouldBeTrue($"{shared} is not there, so no test host can state the endpoint options it sets");

        var faults = new List<string>();
        foreach (var file in Directory.EnumerateFiles(tests, "*.cs", SearchOption.AllDirectories))
        {
            if (IsBuildOutput(tests, file) || string.Equals(Path.GetFullPath(file), Path.GetFullPath(shared), StringComparison.Ordinal))
            {
                continue;
            }

            var lines = File.ReadAllLines(file);
            for (var index = 0; index < lines.Length; index++)
            {
                var line = lines[index];
                if (DirectCall().IsMatch(line)
                    && !line.TrimStart().StartsWith("//", StringComparison.Ordinal)
                    && !line.Contains("Should.Throw", StringComparison.Ordinal))
                {
                    faults.Add($"{Path.GetRelativePath(tests, file).Replace('\\', '/')}:{index + 1} starts FastEndpoints with UseFastEndpoints; call FastEndpointsTestHost.Serve and state the route prefix and the configurator");
                }
            }
        }

        faults.ShouldBeEmpty(string.Join(Environment.NewLine, faults));
    }

    // A call of UseFastEndpoints on any receiver.
    [GeneratedRegex(@"\.UseFastEndpoints\s*\(", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex DirectCall();

    // A file under a project's bin or obj folder is build output, not source.
    private static bool IsBuildOutput(string tests, string file)
        => Path.GetRelativePath(tests, file).Replace('\\', '/').Split('/')
            .Any(part => string.Equals(part, "bin", StringComparison.Ordinal) || string.Equals(part, "obj", StringComparison.Ordinal));

    // The repository's public folder: the one above the test's output that holds the solution.
    private static string PublicFolder()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "FdwReferenceServiceTypes.slnx")))
            {
                return folder.FullName;
            }
        }

        throw new InvalidOperationException($"No folder above {AppContext.BaseDirectory} holds FdwReferenceServiceTypes.slnx, so the test sources cannot be read");
    }
}
