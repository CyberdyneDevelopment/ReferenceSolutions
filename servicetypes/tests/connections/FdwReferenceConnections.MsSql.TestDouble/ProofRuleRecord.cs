using Fdw.Data;

namespace FdwReferenceConnections.MsSql.TestDouble;

/// <summary>
/// The record a rule is saved as in the FDW-6345 proofs: the fields the save writes; the database provides the versioning columns. It lives in this library, not in
/// the test project, so the mapper the generator makes for it is registered (an executable registers the options of the assemblies it references only).
/// </summary>
[GenerateMapper]
public sealed class ProofRuleRecord
{
    /// <summary>Gets or sets the rule's durable Id, the container's Logical key.</summary>
    public Guid Id { get; set; }

    /// <summary>Gets or sets the rule's name.</summary>
    public string Name { get; set; } = string.Empty;
}
