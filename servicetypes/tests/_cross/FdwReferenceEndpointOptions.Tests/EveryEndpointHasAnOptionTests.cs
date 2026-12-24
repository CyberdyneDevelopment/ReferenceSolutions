using System.Reflection;
using System.Text.RegularExpressions;
using FastEndpoints;
using Fdw.Collections.Attributes;
using Fdw.Web.RestEndpoints.EndpointTypeOptions;

namespace FdwReferenceEndpointOptions.Tests;

/// <summary>
/// Every concrete endpoint class under <c>public/src</c> has an option (FDW-7986). The endpoints register with discovery off, so a route is served only because an
/// option declares its endpoint class: <c>PATCH /datasets/{Name}/convert</c> shipped in 1.6.0 as a class with no option, answered 404, and nothing failed.
/// The projects are read off the source tree and not listed here, so one that declares an endpoint and is not referenced by this project fails the check.
/// </summary>
[Trait("Category", "Api")]
public sealed partial class EveryEndpointHasAnOptionTests
{
    [Fact]
    [Trait("Priority", "P0")]
    public void EveryConcreteEndpointClassOfTheSourceHasAnOption()
    {
        var projects = ProjectsDeclaringAnEndpoint();
        projects.ShouldNotBeEmpty("no project under public/src declares an endpoint class, so the source tree was not read");

        var endpoints = new List<Type>();
        var declared = new HashSet<Type>();
        var faults = new List<string>();
        foreach (var project in projects)
        {
            if (!File.Exists(Path.Combine(AppContext.BaseDirectory, project + ".dll")))
            {
                faults.Add($"{project} declares an endpoint class and this test project does not reference it, so its endpoints are not checked: add the reference");
                continue;
            }

            var concrete = Assembly.Load(new AssemblyName(project)).GetTypes().Where(type => type is { IsClass: true, IsAbstract: false }).ToList();
            endpoints.AddRange(concrete.Where(type => typeof(BaseEndpoint).IsAssignableFrom(type)));

            // An option counts when it carries [TypeOption], which is what puts it in a collection; its endpoint type is the one it answers itself.
            declared.UnionWith(concrete
                .Where(type => typeof(EndpointTypeOptionBase).IsAssignableFrom(type) && type.IsDefined(typeof(TypeOptionAttribute), inherit: false))
                .Select(type => ((EndpointTypeOptionBase)Activator.CreateInstance(type)!).EndpointType));
        }

        faults.AddRange(endpoints.Where(endpoint => !declared.Contains(endpoint)).Select(endpoint => $"{endpoint.FullName} has no option, so its route is not served"));
        faults.ShouldBeEmpty(string.Join(Environment.NewLine, faults));
    }

    // A class that is neither abstract nor static and whose name ends in Endpoint, which is how every endpoint class of this repository is declared.
    [GeneratedRegex(@"^[ \t]*(?:(?:public|internal|sealed|partial)[ \t]+)*class[ \t]+\w+Endpoint\b", RegexOptions.Multiline | RegexOptions.CultureInvariant, 1000)]
    private static partial Regex EndpointClassDeclaration();

    // The names of the projects under public/src with a source file that declares an endpoint class. A project's assembly takes the project's name.
    private static List<string> ProjectsDeclaringAnEndpoint()
        => Directory.EnumerateFiles(Path.Combine(PublicFolder(), "src"), "*.csproj", SearchOption.AllDirectories)
            .Where(project => Directory.EnumerateFiles(Path.GetDirectoryName(project)!, "*.cs", SearchOption.AllDirectories)
                .Any(file => EndpointClassDeclaration().IsMatch(File.ReadAllText(file))))
            .Select(project => Path.GetFileNameWithoutExtension(project))
            .ToList();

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

        throw new InvalidOperationException($"No folder above {AppContext.BaseDirectory} holds FdwReferenceServiceTypes.slnx, so the endpoint projects cannot be read");
    }
}
