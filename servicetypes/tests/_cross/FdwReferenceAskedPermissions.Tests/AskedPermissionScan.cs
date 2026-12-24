using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace FdwReferenceAskedPermissions.Tests;

/// <summary>
/// Reads source for the permissions it asks (FDW-9167). A route, a mover or a service asks a permission in one of three ways, and each is read the way the code states it:
/// a string literal of the shape <c>resource:action</c> (a policy, a constant, an argument of <c>PermissionCoverage.Covers</c>), the permission of one item
/// (<c>$"datasets/{id}:write"</c>, asked as the resource's own action), and the policy a route derives from its resource name (<c>$"{ResourceName}:read"</c> in the CRUD, query and trigger
/// endpoint bases), read from the route's base class and its <c>ResourceName</c>.
/// </summary>
internal static partial class AskedPermissionScan
{
    /// <summary>Every permission asked by the <c>.cs</c> files under <paramref name="sourceRoot"/>, outside <c>obj</c> and <c>bin</c>.</summary>
    /// <param name="sourceRoot">The source folder.</param>
    /// <returns>Each ask, with its file and line.</returns>
    internal static IReadOnlyList<AskedPermission> OfSourceFolder(string sourceRoot) =>
        [.. Directory.EnumerateFiles(sourceRoot, "*.cs", SearchOption.AllDirectories)
            .Where(file => !IsBuildOutput(file))
            .SelectMany(file => OfText(Path.GetRelativePath(sourceRoot, file).Replace('\\', '/'), File.ReadAllText(file)))];

    /// <summary>Every permission asked by one file's text.</summary>
    /// <param name="file">The file's name, as it is shown.</param>
    /// <param name="text">The file's text.</param>
    /// <returns>Each ask, with its line.</returns>
    internal static IReadOnlyList<AskedPermission> OfText(string file, string text)
    {
        var asks = new List<AskedPermission>();
        foreach (System.Text.RegularExpressions.Match literal in Literal().Matches(text))
        {
            if (OnCommentLine(text, literal.Index))
                continue;

            // A policy may name several permissions of which any one is enough, joined by a bar.
            foreach (var part in literal.Groups[1].Value.Split('|').Where(part => Shape().IsMatch(part)))
                asks.Add(new AskedPermission(part, file, LineOf(text, literal.Index), "a literal"));
        }

        foreach (System.Text.RegularExpressions.Match ofOneItem in OfOneItem().Matches(text))
        {
            if (!OnCommentLine(text, ofOneItem.Index))
                asks.Add(new AskedPermission($"{ofOneItem.Groups[1].Value}:{ofOneItem.Groups[2].Value}", file, LineOf(text, ofOneItem.Index), "the permission of one item"));
        }

        foreach (System.Text.RegularExpressions.Match resource in ResourceNameLiteral().Matches(text))
        {
            if (DerivedAction(text, resource.Index) is { } action)
                asks.Add(new AskedPermission($"{resource.Groups[1].Value}:{action}", file, LineOf(text, resource.Index), "derived from the resource name"));
        }

        return asks;
    }

    // The action the route's base class asks of its resource, unless the file overrides that policy or lets the resource decide access. Null when it asks none.
    private static string? DerivedAction(string text, int resourceNameIndex)
    {
        var declarations = ClassDeclaration().Matches(text[..resourceNameIndex]);
        if (declarations.Count == 0)
            return null;

        var action = ActionOf(declarations[^1].Groups[1].Value);
        return action is null
            || text.Contains("ResourceDecidesAccess => true", StringComparison.Ordinal)
            || OverridesPolicy(text, action)
            ? null
            : action;
    }

    private static string? ActionOf(string baseTypes)
    {
        if (WriteBase().IsMatch(baseTypes))
            return "write";

        if (DeleteBase().IsMatch(baseTypes))
            return "delete";

        if (ReadBase().IsMatch(baseTypes))
            return "read";

        return baseTypes.Contains("TriggerEndpointBase", StringComparison.Ordinal) ? "execute" : null;
    }

    // The file states the policy itself, as a literal or a constant: a literal is read as one, and a constant such as the platform administrator's policy is not a permission.
    private static bool OverridesPolicy(string text, string action) =>
        PolicyOverride().Matches(text).Any(found => string.Equals(found.Groups[1].Value, action, StringComparison.OrdinalIgnoreCase));

    private static bool IsBuildOutput(string file) =>
        file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
        || file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal);

    private static bool OnCommentLine(string text, int index) => text.AsSpan(text.LastIndexOf('\n', index) + 1).TrimStart().StartsWith("//", StringComparison.Ordinal);

    private static int LineOf(string text, int index) => text.AsSpan(0, index).Count('\n') + 1;

    [GeneratedRegex("\"([^\"\\\\\\r\\n]+)\"", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Literal();

    [GeneratedRegex(@"^[a-z][a-z0-9-]*(?:/[a-z0-9-]+)*:[a-z*][a-z0-9-]*$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Shape();

    [GeneratedRegex(@"\$""([a-z][a-z0-9-]*)/\{[^}]+\}:([a-z][a-z0-9-]*)""", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex OfOneItem();

    [GeneratedRegex(@"ResourceName\s*(?:=>|\{\s*get;\s*\}\s*=)\s*""([^""]+)""", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ResourceNameLiteral();

    [GeneratedRegex(@"class\s+\w+[^{;]*?:\s*([^{;]+)", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ClassDeclaration();

    [GeneratedRegex(@"\b(Read|Write|Delete|Execute)Policy\s*=>\s*(?!\$""\{ResourceName\})", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex PolicyOverride();

    [GeneratedRegex("CrudCreate|CrudUpdate|UpdateByProperty|CreateEndpoint", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex WriteBase();

    [GeneratedRegex("CrudDelete|DeleteByProperty", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex DeleteBase();

    [GeneratedRegex("CrudGet|CrudList|CrudPage|GetByProperty|LookupEndpointBase|QueryDomainEndpointBase", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ReadBase();
}
