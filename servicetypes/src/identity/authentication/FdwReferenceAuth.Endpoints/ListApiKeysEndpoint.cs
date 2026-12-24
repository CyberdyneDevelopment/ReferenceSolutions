using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Users;
using Fdw.Services.Users.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceAuth.Endpoints;

/// <summary>
/// List an account's API keys.
/// </summary>
[ExcludeFromCodeCoverage]
public class ListApiKeysEndpoint : ListApiKeysEndpointBase
{
    /// <inheritdoc />
    public ListApiKeysEndpoint(
        IUserConfigurationProvider userProvider,
        ILogger<ListApiKeysEndpoint> logger)
        : base(logger, userProvider)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Summary(s =>
        {
            s.Summary = "List an account's API keys";
            s.Description = "User keys and agent keys in one list. Raw keys are never listed.";
        });
        Tags("Users");
    }
}
