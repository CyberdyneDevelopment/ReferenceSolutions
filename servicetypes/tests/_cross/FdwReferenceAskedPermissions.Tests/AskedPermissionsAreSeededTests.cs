using System;
using System.IO;
using System.Linq;

namespace FdwReferenceAskedPermissions.Tests;

/// <summary>
/// FDW-9174: every permission reference-servicetypes source asks is one the seed inserts. A route that asks a permission no seed inserts refuses every caller and no other test notices
/// (the fault of FDW-9165 and FDW-9167 in the framework). The scan reads what the source asks (<see cref="AskedPermissionScan"/>) and the names the real seed inserts into
/// <c>authz.Permission</c> (<see cref="SeedPermissionCatalogue"/>), so there is no second list to keep in step.
/// </summary>
/// <remarks>
/// The seed is found at <c>FDW_TEST_DATABASES_SEED_PATH</c> (a checkout of the databases-seed repository) or, with that unset, in a <c>databases-seed</c> folder beside the repository at any
/// folder above the test output. With neither the test reports a visible skip, never a pass.
/// </remarks>
[Trait("Priority", "P0")]
[Trait("Category", "Authorization")]
public sealed class AskedPermissionsAreSeededTests
{
    private const string SeedPathVariable = "FDW_TEST_DATABASES_SEED_PATH";

    // A floor for the scan itself: the source asks well over this many permissions today (44), so a scan that finds fewer has stopped reading something rather than found a quiet source.
    private const int FewestAskedPermissionsASourceFolderGives = 30;

    private const int FewestPermissionsASeedFolderGives = 100;

    // Strings of the shape resource:action that source holds and that no role holds, because they are not permissions: the two authentication type names a token carries and the platform
    // administrator's policy, which the Admin role answers by being held in the global tenant (the framework's FdwAuthorizationPolicyProvider.SystemAdminPolicy).
    private static readonly string[] NotPermissions = ["fdw:opaque-credential", "fdw:session", "system:admin"];

    [Fact]
    public void EveryPermissionReferenceServiceTypesSourceAsksIsOneTheSeedInserts()
    {
        var seed = SeedFolder();
        if (seed is null)
            Assert.Skip($"Set {SeedPathVariable} to a checkout of the databases-seed repository, or put one beside this repository, to check the permissions the source asks against the seed.");

        var inSeed = SeedPermissionCatalogue.OfFolder(seed);
        inSeed.Count.ShouldBeGreaterThan(FewestPermissionsASeedFolderGives, $"the permission inserts of {seed} were not found");

        var asks = AskedPermissionScan.OfSourceFolder(SourceRoot());
        asks.Select(ask => ask.Permission).Distinct(StringComparer.Ordinal).Count().ShouldBeGreaterThan(FewestAskedPermissionsASourceFolderGives);

        var notSeeded = asks.Where(ask => !inSeed.Contains(ask.Permission) && !NotPermissions.Contains(ask.Permission, StringComparer.Ordinal)).ToArray();

        notSeeded.ShouldBeEmpty(
            "These permissions are asked by a route or service of reference-servicetypes and no seed inserts them, so every caller is refused. Ask the permission the sibling route asks, or seed the permission:\n"
            + string.Join('\n', notSeeded.Select(ask => $"  {ask.Permission}  {ask.File}:{ask.Line} ({ask.How})")));
    }

    [Fact]
    public void AnAskTheSeedLacksIsFoundAndNamesItsFileAndLine()
    {
        var asks = AskedPermissionScan.OfText(
            "Routes/Thing.cs",
            "public abstract class TriggerThingEndpointBase : TriggerEndpointBase<Request>\n{\n    protected override string ResourceName => \"things\";\n}\n");
        var inSeed = SeedPermissionCatalogue.OfText("INSERT INTO authz.Permission (Id, [Name], Domain)\nSELECT NEWID(), v.Name, 'Permission'\nFROM (VALUES\n    ('things:read', 'things')\n) AS v(Name, Domain);\n").ToHashSet(StringComparer.Ordinal);

        var notSeeded = asks.Where(ask => !inSeed.Contains(ask.Permission)).ToArray();

        notSeeded.Select(ask => ask.Permission).ShouldBe(["things:execute"]);
        notSeeded[0].File.ShouldBe("Routes/Thing.cs");
        notSeeded[0].Line.ShouldBe(3);
    }

    [Fact]
    public void ARouteThatStatesItsPolicyIsReadByWhatItStatesAndNotByItsResourceName()
    {
        var asks = AskedPermissionScan.OfText(
            "Route.cs",
            "public abstract class ListThingsEndpointBase : CrudListEndpointBase<Dto>\n{\n    protected override string ResourceName => \"things\";\n    protected override string ReadPolicy => \"settings/role:read\";\n}\n");

        asks.Select(ask => ask.Permission).ShouldBe(["settings/role:read"]);
    }

    [Fact]
    public void ARouteThatLetsItsResourceDecideAccessAsksNoDerivedPermission()
    {
        var asks = AskedPermissionScan.OfText(
            "Route.cs",
            "public abstract class AttachEndpointBase : CrudCreateEndpointBase<Request, Dto>\n{\n    protected override string ResourceName => \"workspaces\";\n    protected override bool ResourceDecidesAccess => true;\n}\n");

        asks.ShouldBeEmpty();
    }

    [Fact]
    public void ACommentAndAStringThatIsNotAPermissionAreNotAsks()
    {
        var asks = AskedPermissionScan.OfText("Notes.cs", "// asks \"things:read\" once\nvar url = \"http://host\";\nvar text = \"Resource: x\";\n");

        asks.ShouldBeEmpty();
    }

    [Fact]
    public void APolicyThatNamesSeveralPermissionsAsksEachOfThem()
    {
        var asks = AskedPermissionScan.OfText("Route.cs", "Policies(\"pipelines:read|schedules:read\");\n");

        asks.Select(ask => ask.Permission).ShouldBe(["pipelines:read", "schedules:read"]);
    }

    [Fact]
    public void ASeedFileThatInsertsPermissionsIsReadByTheStatementsItWritesAndNotByItsComments()
    {
        var names = SeedPermissionCatalogue.OfText(
            "-- INSERT INTO authz.Permission (Name) VALUES ('commented:out');\n"
            + "INSERT INTO authz.Permission (Id, [Name], Domain)\n"
            + "SELECT NEWID(), v.Name, 'Permission'\n"
            + "FROM (VALUES\n"
            + "    ('things:read', 'things'),\n"
            + "    ('settings/role:write', 'settings/role')\n"
            + ") AS v(Name, Domain);\n"
            + "INSERT INTO authz.PermissionConfiguration (PermissionRowId) VALUES ('configured:not');\n"
            + "GO\n"
            + "INSERT INTO authz.RolePermission (RoleId, PermissionName) VALUES ('granted:not', 'x');\n");

        names.ShouldBe(["things:read", "settings/role:write"], ignoreOrder: true);
    }

    private static string? SeedFolder()
    {
        if (Environment.GetEnvironmentVariable(SeedPathVariable) is { Length: > 0 } stated)
        {
            var folder = Path.Combine(stated, "ConfigurationDb", "seed");
            return Directory.Exists(folder)
                ? folder
                : throw new DirectoryNotFoundException($"{SeedPathVariable} is set to '{stated}', which holds no ConfigurationDb/seed folder.");
        }

        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var beside = Path.Combine(directory.FullName, "databases-seed", "ConfigurationDb", "seed");
            if (Directory.Exists(beside))
                return beside;
        }

        return null;
    }

    private static string SourceRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            // The folder that holds both Directory.Build.props and src/ is the repository's own root, here and in the GitHub mirror, so it is found by that marker and by no folder's name.
            if (File.Exists(Path.Combine(directory.FullName, "Directory.Build.props")) && Directory.Exists(Path.Combine(directory.FullName, "src")))
                return Path.Combine(directory.FullName, "src");
        }

        throw new DirectoryNotFoundException("The source folder, beside Directory.Build.props, was not found above the test output folder.");
    }
}
