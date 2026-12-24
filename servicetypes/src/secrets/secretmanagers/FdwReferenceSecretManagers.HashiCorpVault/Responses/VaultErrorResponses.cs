using System.Diagnostics.CodeAnalysis;
using Fdw.Collections;
using Fdw.Collections.Attributes;
using Fdw.Messages;

namespace FdwReferenceSecretManagers.HashiCorpVault.Responses;

/// <summary>
/// The statuses Vault answers a failed request with that the secret manager tells apart, found by the number (<c>ByStatus</c>); a status
/// that matches none gets <c>NotFound</c> and is reported as Vault returning an error.
/// </summary>
[ExcludeFromCodeCoverage]
[TypeCollection(typeof(VaultErrorResponseBase), typeof(IVaultErrorResponse), typeof(VaultErrorResponses))]
public abstract partial class VaultErrorResponses : TypeCollectionBase<VaultErrorResponseBase, IVaultErrorResponse>
{
}
