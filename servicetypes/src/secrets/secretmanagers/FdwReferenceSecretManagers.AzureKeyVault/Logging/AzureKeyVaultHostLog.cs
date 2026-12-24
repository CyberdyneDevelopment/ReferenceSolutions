using Fdw.MessageLogging;
using Fdw.Messages;
using Microsoft.Extensions.Logging;

namespace FdwReferenceSecretManagers.AzureKeyVault.Logging;

/// <summary>
/// The messages about which hosts an Azure Key Vault address may be on (FDW-8804).
/// </summary>
[MessageLoggingTypeCode("AZUREKEYVAULT")]
public static partial class AzureKeyVaultHostLog
{
    /// <summary>A vault address is not on any host the type accepts.</summary>
    /// <param name="logger">The logger instance.</param>
    /// <param name="suffixes">The accepted host suffixes, as a comma-separated list.</param>
    /// <returns>The structured message.</returns>
    [MessageLogging(EventId = 21015, Level = LogLevel.Warning, Message = "VaultUri must be an https address on a host ending in one of: {suffixes}")]
    public static partial IGenericMessage VaultUriHostRefused(ILogger logger, string suffixes);

    /// <summary>The Azure Key Vault secret manager type is not registered, so the accepted hosts cannot be read.</summary>
    /// <param name="logger">The logger instance.</param>
    /// <param name="typeName">The type's name.</param>
    /// <returns>The structured message.</returns>
    [MessageLogging(EventId = 61008, Level = LogLevel.Error, Message = "The secret manager type '{typeName}' is not registered, so the hosts a vault address may be on cannot be read")]
    public static partial IGenericMessage TypeNotRegistered(ILogger logger, string typeName);

    /// <summary>The type declares no usable list of accepted host suffixes.</summary>
    /// <param name="logger">The logger instance.</param>
    /// <param name="typeName">The type's name.</param>
    /// <param name="fieldName">The declared field.</param>
    /// <returns>The structured message.</returns>
    [MessageLogging(EventId = 61009, Level = LogLevel.Error, Message = "The secret manager type '{typeName}' declares no usable {fieldName}: it must be a list of host suffixes, none of them blank")]
    public static partial IGenericMessage HostSuffixesNotDeclared(ILogger logger, string typeName, string fieldName);
}
