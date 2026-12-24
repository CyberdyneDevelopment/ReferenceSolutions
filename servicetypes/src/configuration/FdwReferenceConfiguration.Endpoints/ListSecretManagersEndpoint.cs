using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.SecretManagers.Abstractions;
using Fdw.Services.SecretManagers.Endpoints;

using Microsoft.Extensions.Logging;

namespace FdwReferenceSecretManagers.Endpoints;

/// <summary>
/// Lists all configured secret managers.
/// </summary>
[ExcludeFromCodeCoverage]
public class ListSecretManagersEndpoint : ListSecretManagersEndpointBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ListSecretManagersEndpoint"/> class.
    /// </summary>
    public ListSecretManagersEndpoint(
        IDomainMemberPageProvider<ISecretManagerImplementationConfiguration> secretManagers,
        ILogger<ListSecretManagersEndpoint>? logger = null)
        : base(secretManagers, logger!)
    {
    }

    /// <inheritdoc/>
    protected override void ConfigureEndpoint()
    {
        Tags("SecretManagers");
    }
}
