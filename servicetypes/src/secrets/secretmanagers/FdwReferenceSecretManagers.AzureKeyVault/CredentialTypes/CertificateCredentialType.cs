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
/// Azure credential type that uses certificate-based authentication.
/// </summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(AzureCredentialTypes), "Certificate")]
public sealed class CertificateCredentialType : AzureCredentialTypeBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="CertificateCredentialType"/> class.
    /// </summary>
    public CertificateCredentialType() : base("Certificate") { }

    /// <inheritdoc/>
    /// <remarks>Its errors are Azure's own, such as an expired client secret, which an operator needs to read (FDW-8599).</remarks>
    public override bool ErrorTextCanBeShown => true;

    /// <inheritdoc/>
    public override TokenCredential Create(AzureKeyVaultConfiguration config)
    {
        if (string.IsNullOrWhiteSpace(config.TenantId) ||
            string.IsNullOrWhiteSpace(config.ClientId) ||
            string.IsNullOrWhiteSpace(config.CertificatePath))
        {
            throw new InvalidOperationException(
                "TenantId, ClientId, and CertificatePath are required for Certificate authentication");
        }

        return new ClientCertificateCredential(
            config.TenantId,
            config.ClientId,
            config.CertificatePath);
    }

    /// <inheritdoc/>
    public override IGenericResult<TokenCredential> Create(AzureKeyVaultConfiguration config, AzureCredentialContext context)
    {
        if (string.IsNullOrWhiteSpace(config.TenantId))
            return GenericResult<TokenCredential>.Failure(AzureKeyVaultCredentialLog.ValueMissing(context.Logger, context.SecretManagerName, nameof(config.TenantId), Name));
        if (string.IsNullOrWhiteSpace(config.ClientId))
            return GenericResult<TokenCredential>.Failure(AzureKeyVaultCredentialLog.ValueMissing(context.Logger, context.SecretManagerName, nameof(config.ClientId), Name));
        if (string.IsNullOrWhiteSpace(config.CertificatePath))
            return GenericResult<TokenCredential>.Failure(AzureKeyVaultCredentialLog.ValueMissing(context.Logger, context.SecretManagerName, nameof(config.CertificatePath), Name));

        return GenericResult<TokenCredential>.Success(Create(config));
    }
}
