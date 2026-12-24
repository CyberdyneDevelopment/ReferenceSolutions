using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.Messages;
using Fdw.Results;
using FdwReferenceSecretManagers.HashiCorpVault.Logging;
using Microsoft.Extensions.Logging;

namespace FdwReferenceSecretManagers.HashiCorpVault.Responses;

/// <summary>Vault authenticated the caller but its policy forbids this path: a grant problem an operator fixes in Vault, materially different from a bad credential.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(VaultErrorResponses), "PermissionDenied")]
public sealed class VaultPermissionDeniedResponse : VaultErrorResponseBase
{
    /// <summary>Initializes a new instance of the <see cref="VaultPermissionDeniedResponse"/> class.</summary>
    public VaultPermissionDeniedResponse()
        : base("PermissionDenied", 403, true)
    {
    }

    /// <inheritdoc/>
    public override IGenericMessage Describe(ILogger logger, VaultReadContext context, string path, string errorDetail) =>
        VaultLog.PermissionDenied(logger, context.ConfigurationName, path, errorDetail);
}
