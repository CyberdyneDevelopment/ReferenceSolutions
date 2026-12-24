namespace FdwReferenceAskedPermissions.Tests;

/// <summary>A permission a source file asks, where, and by which form of asking.</summary>
/// <param name="Permission">The permission, <c>resource:action</c>.</param>
/// <param name="File">The file, relative to the source folder.</param>
/// <param name="Line">The line.</param>
/// <param name="How">How the file asks it: a literal, the permission of one item, or derived from the route's resource name.</param>
internal sealed record AskedPermission(string Permission, string File, int Line, string How);
