using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.Messages;
using Fdw.Results;
using FdwReferenceSecretManagers.HashiCorpVault.Logging;
using Microsoft.Extensions.Logging;

namespace FdwReferenceSecretManagers.HashiCorpVault.Responses;

/// <summary>Vault has nothing at the path.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(VaultErrorResponses), "NothingAtPath")]
public sealed class VaultNothingAtPathResponse : VaultErrorResponseBase
{
    /// <summary>Initializes a new instance of the <see cref="VaultNothingAtPathResponse"/> class.</summary>
    public VaultNothingAtPathResponse()
        : base("NothingAtPath", 404, false)
    {
    }

    /// <inheritdoc/>
    public override IGenericMessage Describe(ILogger logger, VaultReadContext context, string path, string errorDetail) =>
        VaultLog.SecretNotFound(logger, context.ConfigurationName, path);
}
