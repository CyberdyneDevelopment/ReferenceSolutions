namespace FdwReferenceConnections.DocumentRecords.Rows;

/// <summary>A principal as the child-row JSON of a definition read carries it, before its kind is resolved (FDW-9096).</summary>
/// <param name="Kind">The stored principal kind name.</param>
/// <param name="Value">The stored value.</param>
internal sealed record StoredPrincipal(string Kind, string Value);
