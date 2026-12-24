using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.Messages;
using Fdw.Results;
using FdwReferenceSecretManagers.HashiCorpVault.Logging;
using Microsoft.Extensions.Logging;

namespace FdwReferenceSecretManagers.HashiCorpVault.Responses;

/// <summary>Vault rejected the credential the process logged in with.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(VaultErrorResponses), "Unauthorized")]
public sealed class VaultUnauthorizedResponse : VaultErrorResponseBase
{
    /// <summary>Initializes a new instance of the <see cref="VaultUnauthorizedResponse"/> class.</summary>
    public VaultUnauthorizedResponse()
        : base("Unauthorized", 401, true)
    {
    }

    /// <inheritdoc/>
    public override IGenericMessage Describe(ILogger logger, VaultReadContext context, string path, string errorDetail) =>
        VaultLog.AuthenticationRejected(logger, context.ConfigurationName, context.AuthMethod.Name, errorDetail);
}
