using Fdw.Documents.Records.Abstractions.Definitions;

namespace FdwReferenceConnections.DocumentRecords.Rows;

/// <summary>Who a definition names, as stored: a principal kind and its value (FDW-9096).</summary>
/// <param name="Kind">The principal kind, resolved from its stored name.</param>
/// <param name="Value">The id, role or address the kind says what it is.</param>
internal sealed record PrincipalValue(IPrincipalKind Kind, string Value) : IDefinitionPrincipal;
