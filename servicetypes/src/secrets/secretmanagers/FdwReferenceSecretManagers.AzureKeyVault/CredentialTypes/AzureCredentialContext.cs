using Azure.Core.Pipeline;
using Microsoft.Extensions.Logging;

namespace FdwReferenceSecretManagers.AzureKeyVault.CredentialTypes;

/// <summary>
/// What an Azure credential is built from besides its configuration (FDW-8561).
/// </summary>
/// <remarks>
/// A class and not a record: a record's generated ToString would print the client secret.
/// </remarks>
public sealed class AzureCredentialContext
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AzureCredentialContext"/> class.
    /// </summary>
    /// <param name="secretManagerName">The name of the secret manager being built, for its messages.</param>
    /// <param name="clientSecret">The resolved client secret, or null for a method that uses none.</param>
    /// <param name="transport">The HTTP transport the credential uses, or null for the Azure SDK's own.</param>
    /// <param name="logger">The logger a refusal is written to.</param>
    public AzureCredentialContext(string secretManagerName, string? clientSecret, HttpPipelineTransport? transport, ILogger logger)
    {
        SecretManagerName = secretManagerName;
        ClientSecret = clientSecret;
        Transport = transport;
        Logger = logger;
    }

    /// <summary>Gets the name of the secret manager being built.</summary>
    public string SecretManagerName { get; }

    /// <summary>Gets the resolved client secret. It is never logged and never written to the configuration.</summary>
    public string? ClientSecret { get; }

    /// <summary>Gets the HTTP transport the credential uses, or null for the Azure SDK's own.</summary>
    public HttpPipelineTransport? Transport { get; }

    /// <summary>Gets the logger a refusal is written to.</summary>
    public ILogger Logger { get; }
}
