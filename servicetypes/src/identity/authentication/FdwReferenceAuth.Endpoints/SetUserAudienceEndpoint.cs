using Fdw.Services.Multitenancy.Abstractions;
using Fdw.Services.Users;
using Fdw.Services.Users.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceAuth.Endpoints;

/// <summary>
/// Endpoint to set the tenant a user serves (platform administrators).
/// </summary>
public class SetUserAudienceEndpoint : SetUserAudienceEndpointBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SetUserAudienceEndpoint"/> class.
    /// </summary>
    public SetUserAudienceEndpoint(
        IUserConfigurationProvider users,
        ITenantProvider tenants,
        ILogger<SetUserAudienceEndpoint> logger)
        : base(users, tenants, logger)
    {
    }

    /// <inheritdoc/>
    protected override void ConfigureEndpoint()
    {
        Tags("Users");
    }
}
