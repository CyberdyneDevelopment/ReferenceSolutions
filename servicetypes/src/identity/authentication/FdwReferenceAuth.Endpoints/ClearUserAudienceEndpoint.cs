using Fdw.Services.Users;
using Fdw.Services.Users.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceAuth.Endpoints;

/// <summary>
/// Endpoint to clear the tenant a user serves (platform administrators).
/// </summary>
public class ClearUserAudienceEndpoint : ClearUserAudienceEndpointBase
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ClearUserAudienceEndpoint"/> class.
    /// </summary>
    public ClearUserAudienceEndpoint(IUserConfigurationProvider users, ILogger<ClearUserAudienceEndpoint> logger)
        : base(users, logger)
    {
    }

    /// <inheritdoc/>
    protected override void ConfigureEndpoint()
    {
        Tags("Users");
    }
}
