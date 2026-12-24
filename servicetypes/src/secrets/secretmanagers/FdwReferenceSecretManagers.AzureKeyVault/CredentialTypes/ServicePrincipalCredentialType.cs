using System;
using System.Diagnostics.CodeAnalysis;
using Azure.Core;
using Azure.Identity;
using Fdw.Collections.Attributes;
using Fdw.Results;
using FdwReferenceSecretManagers.AzureKeyVault.Configuration;
using FdwReferenceSecretManagers.AzureKeyVault.Logging;

namespace FdwReferenceSecretManagers.AzureKeyVault.CredentialTypes;

/// <summary>
/// Azure credential type that uses service principal (client secret) authentication.
/// </summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(AzureCredentialTypes), "ServicePrincipal")]
public sealed class ServicePrincipalCredentialType : AzureCredentialTypeBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ServicePrincipalCredentialType"/> class.
    /// </summary>
    public ServicePrincipalCredentialType() : base("ServicePrincipal") { }

    /// <inheritdoc/>
    /// <remarks>Its errors are Azure's own, such as an expired client secret, which an operator needs to read (FDW-8599).</remarks>
    public override bool ErrorTextCanBeShown => true;

    /// <inheritdoc/>
    public override bool RequiresClientSecret => true;

    /// <inheritdoc/>
    /// <remarks>A configuration holds no client secret (FDW-8561), so it cannot make this credential alone.</remarks>
    public override TokenCredential Create(AzureKeyVaultConfiguration config)
        => throw new NotSupportedException(
            "A ServicePrincipal credential needs the client secret read from its secret manager: call Create with an AzureCredentialContext.");

    /// <inheritdoc/>
    public override IGenericResult<TokenCredential> Create(AzureKeyVaultConfiguration config, AzureCredentialContext context)
    {
        if (string.IsNullOrWhiteSpace(config.TenantId))
            return GenericResult<TokenCredential>.Failure(AzureKeyVaultCredentialLog.ValueMissing(context.Logger, context.SecretManagerName, nameof(config.TenantId), Name));
        if (string.IsNullOrWhiteSpace(config.ClientId))
            return GenericResult<TokenCredential>.Failure(AzureKeyVaultCredentialLog.ValueMissing(context.Logger, context.SecretManagerName, nameof(config.ClientId), Name));
        if (string.IsNullOrEmpty(context.ClientSecret))
            return GenericResult<TokenCredential>.Failure(AzureKeyVaultCredentialLog.ClientSecretNotResolved(context.Logger, context.SecretManagerName));

        var options = new ClientSecretCredentialOptions();
        if (context.Transport is not null)
            options.Transport = context.Transport;

        return GenericResult<TokenCredential>.Success(
            new ClientSecretCredential(config.TenantId, config.ClientId, context.ClientSecret, options));
    }
}
