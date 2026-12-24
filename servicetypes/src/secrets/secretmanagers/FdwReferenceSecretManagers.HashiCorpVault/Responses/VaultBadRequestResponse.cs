using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.Messages;
using Fdw.Results;
using FdwReferenceSecretManagers.HashiCorpVault.Logging;
using Microsoft.Extensions.Logging;

namespace FdwReferenceSecretManagers.HashiCorpVault.Responses;

/// <summary>Vault rejected the credential the process logged in with.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(VaultErrorResponses), "BadRequest")]
public sealed class VaultBadRequestResponse : VaultErrorResponseBase
{
    /// <summary>Initializes a new instance of the <see cref="VaultBadRequestResponse"/> class.</summary>
    public VaultBadRequestResponse()
        : base("BadRequest", 400, true)
    {
    }

    /// <inheritdoc/>
    public override IGenericMessage Describe(ILogger logger, VaultReadContext context, string path, string errorDetail) =>
        VaultLog.AuthenticationRejected(logger, context.ConfigurationName, context.AuthMethod.Name, errorDetail);
}
