using Fdw.MessageLogging;
using Fdw.Messages;
using Microsoft.Extensions.Logging;

namespace FdwReferenceSecretManagers.AzureKeyVault.Logging;

/// <summary>
/// The messages about the credential an Azure Key Vault secret manager signs in with (FDW-8561). None takes a secret's value.
/// </summary>
[MessageLoggingTypeCode("AZUREKEYVAULT")]
public static partial class AzureKeyVaultCredentialLog
{
    /// <summary>A field the authentication method needs is not stated.</summary>
    /// <param name="logger">The logger instance.</param>
    /// <param name="secretManagerName">The secret manager.</param>
    /// <param name="fieldName">The field.</param>
    /// <param name="authenticationMethod">The authentication method.</param>
    /// <returns>The structured message.</returns>
    [MessageLogging(EventId = 21010, Level = LogLevel.Error, Message = "Azure Key Vault secret manager '{secretManagerName}' states no {fieldName}, which {authenticationMethod} authentication needs")]
    public static partial IGenericMessage ValueMissing(ILogger logger, string secretManagerName, string fieldName, string authenticationMethod);

    /// <summary>A row states a secret itself.</summary>
    /// <param name="logger">The logger instance.</param>
    /// <param name="secretManagerName">The secret manager.</param>
    /// <param name="fieldName">The field that holds the secret.</param>
    /// <returns>The structured message.</returns>
    [MessageLogging(EventId = 21011, Level = LogLevel.Error, Message = "Azure Key Vault secret manager '{secretManagerName}' states a secret in {fieldName}. Clear it; a client secret is read from the secret manager and key that ClientSecretManagerName and ClientSecretKeyName state")]
    public static partial IGenericMessage StoredSecretRefused(ILogger logger, string secretManagerName, string fieldName);

    /// <summary>The credential was asked for without its client secret.</summary>
    /// <param name="logger">The logger instance.</param>
    /// <param name="secretManagerName">The secret manager.</param>
    /// <returns>The structured message.</returns>
    [MessageLogging(EventId = 21012, Level = LogLevel.Error, Message = "Azure Key Vault secret manager '{secretManagerName}' was built without its client secret")]
    public static partial IGenericMessage ClientSecretNotResolved(ILogger logger, string secretManagerName);

    /// <summary>The authentication method is not a registered credential type.</summary>
    /// <param name="logger">The logger instance.</param>
    /// <param name="secretManagerName">The secret manager.</param>
    /// <param name="authenticationMethod">The stated method.</param>
    /// <returns>The structured message.</returns>
    [MessageLogging(EventId = 21013, Level = LogLevel.Error, Message = "Azure Key Vault secret manager '{secretManagerName}' states the authentication method '{authenticationMethod}', which is not registered")]
    public static partial IGenericMessage AuthenticationMethodNotRegistered(ILogger logger, string secretManagerName, string authenticationMethod);

    /// <summary>The references lead back to a manager that is being built.</summary>
    /// <param name="logger">The logger instance.</param>
    /// <param name="secretManagerName">The secret manager.</param>
    /// <returns>The structured message.</returns>
    [MessageLogging(EventId = 61007, Level = LogLevel.Error, Message = "Azure Key Vault secret manager '{secretManagerName}' needs a client secret that can only be read through itself")]
    public static partial IGenericMessage SecretReferenceLoop(ILogger logger, string secretManagerName);

    /// <summary>The client secret could not be read from the manager and key the configuration states.</summary>
    /// <param name="logger">The logger instance.</param>
    /// <param name="secretManagerName">The secret manager.</param>
    /// <param name="sourceManagerName">The secret manager that holds the client secret.</param>
    /// <param name="keyName">The key it is stored under.</param>
    /// <returns>The structured message.</returns>
    [MessageLogging(EventId = 61005, Level = LogLevel.Error, Message = "The client secret of Azure Key Vault secret manager '{secretManagerName}' could not be read from secret manager '{sourceManagerName}', key '{keyName}'")]
    public static partial IGenericMessage ClientSecretReadFailed(ILogger logger, string secretManagerName, string sourceManagerName, string keyName);

    /// <summary>The registered factory builds nothing from a client secret, and the authentication method needs one.</summary>
    /// <param name="logger">The logger instance.</param>
    /// <param name="secretManagerName">The secret manager.</param>
    /// <returns>The structured message.</returns>
    [MessageLogging(EventId = 61006, Level = LogLevel.Error, Message = "Azure Key Vault secret manager '{secretManagerName}' needs a client secret, and the host's registered factory does not take one")]
    public static partial IGenericMessage FactoryTakesNoClientSecret(ILogger logger, string secretManagerName);
}
