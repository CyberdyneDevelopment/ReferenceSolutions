using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace FdwReferenceAskedPermissions.Tests;

/// <summary>
/// Reads the permission catalogue from the seed itself (FDW-9167): the names the ConfigurationDb seed files insert into <c>authz.Permission</c>. A seed file inserts permissions in a statement
/// <c>INSERT INTO authz.Permission ... VALUES ...</c> that ends at a semicolon or a <c>GO</c> line; each name is a quoted <c>resource:action</c>, and comments are not read.
/// </summary>
internal static partial class SeedPermissionCatalogue
{
    /// <summary>The names inserted by every <c>.sql</c> file under <paramref name="seedFolder"/>.</summary>
    /// <param name="seedFolder">The folder of the ConfigurationDb seed files.</param>
    /// <returns>The permission names.</returns>
    internal static IReadOnlySet<string> OfFolder(string seedFolder) =>
        Directory.EnumerateFiles(seedFolder, "*.sql", SearchOption.AllDirectories)
            .SelectMany(file => OfText(File.ReadAllText(file)))
            .ToHashSet(StringComparer.Ordinal);

    /// <summary>The names one file's text inserts into <c>authz.Permission</c>.</summary>
    /// <param name="sql">The file's text.</param>
    /// <returns>The permission names, a name once for each time it is inserted.</returns>
    internal static IEnumerable<string> OfText(string sql) =>
        PermissionInsert().Matches(LineComment().Replace(sql, string.Empty))
            .SelectMany(insert => QuotedName().Matches(insert.Groups[1].Value))
            .Select(name => name.Groups[1].Value);

    [GeneratedRegex(@"--[^\r\n]*", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex LineComment();

    [GeneratedRegex(@"INSERT\s+INTO\s+\[?authz\]?\.\[?Permission\]?\b(.*?)(?:;|^\s*GO\s*$)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Multiline, matchTimeoutMilliseconds: 1000)]
    private static partial Regex PermissionInsert();

    [GeneratedRegex(@"'([a-z][a-z0-9-]*(?:/[a-z0-9-]+)*:[a-z*][a-z0-9-]*)'", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex QuotedName();
}
