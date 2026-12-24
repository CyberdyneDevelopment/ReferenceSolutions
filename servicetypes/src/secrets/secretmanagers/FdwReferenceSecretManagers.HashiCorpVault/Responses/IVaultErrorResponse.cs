using Fdw.Collections;
using Fdw.Collections.Attributes;
using Fdw.Messages;
using Fdw.Results;
using Microsoft.Extensions.Logging;

namespace FdwReferenceSecretManagers.HashiCorpVault.Responses;

/// <summary>What the secret manager says about one HTTP status Vault answers a request with when it is not a success.</summary>
public interface IVaultErrorResponse : ITypeOption<int, IVaultErrorResponse>
{
    /// <summary>Gets the HTTP status code Vault answers with.</summary>
    [TypeLookup("ByStatus")]
    int Status { get; }

    /// <summary>Gets a value saying whether the message reads the errors Vault's body lists.</summary>
    bool ReportsErrorDetail { get; }

    /// <summary>Builds the structured message for this status.</summary>
    /// <param name="logger">The logger the message is written to.</param>
    /// <param name="context">The read that was refused.</param>
    /// <param name="path">The path the request named.</param>
    /// <param name="errorDetail">The errors Vault's body lists, read only when <see cref="ReportsErrorDetail"/> is true.</param>
    /// <returns>The structured message.</returns>
    IGenericMessage Describe(ILogger logger, VaultReadContext context, string path, string errorDetail);
}
