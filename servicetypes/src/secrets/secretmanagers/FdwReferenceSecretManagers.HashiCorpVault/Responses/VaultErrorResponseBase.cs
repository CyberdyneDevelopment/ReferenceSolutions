using System.Diagnostics.CodeAnalysis;
using Fdw.Collections;
using Fdw.Collections.Attributes;
using Fdw.Messages;
using Fdw.Results;
using Microsoft.Extensions.Logging;

namespace FdwReferenceSecretManagers.HashiCorpVault.Responses;

/// <summary>The type the Vault error response collection is built on.</summary>
[ExcludeFromCodeCoverage]
public abstract class VaultErrorResponseBase : TypeOptionBase<VaultErrorResponseBase>, IVaultErrorResponse
{
    /// <summary>Initializes the response with the name and HTTP status the collection finds it by.</summary>
    /// <param name="name">The response's name.</param>
    /// <param name="status">The HTTP status code Vault answers with.</param>
    /// <param name="reportsErrorDetail">Whether the message reads the errors Vault's body lists.</param>
    protected VaultErrorResponseBase(string name, int status, bool reportsErrorDetail)
        : base(name)
    {
        Status = status;
        ReportsErrorDetail = reportsErrorDetail;
    }

    /// <summary>Gets the HTTP status code Vault answers with.</summary>
    [TypeLookup("ByStatus")]
    public int Status { get; }

    /// <inheritdoc/>
    public bool ReportsErrorDetail { get; }

    /// <inheritdoc/>
    public abstract IGenericMessage Describe(ILogger logger, VaultReadContext context, string path, string errorDetail);
}
