using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Data.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDataStores.Endpoints;

/// <summary>
/// List the permissions a data option rule may require of the caller. (FDW-6339, declared by FDW-6348). The host's closure of the base class from Fdw.Services.Data.Endpoints; FDW-6489 built it: it answers
/// through the rule service.
/// </summary>
[ExcludeFromCodeCoverage]
public class ListDataOptionPermissionsEndpoint : ListDataOptionPermissionsEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="ListDataOptionPermissionsEndpoint"/> class.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="authContext">The service the route answers through.</param>
    public ListDataOptionPermissionsEndpoint(ILogger<ListDataOptionPermissionsEndpoint> logger, IAuthenticationContextAccessor authContext)
        : base(logger, authContext)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("DataStores");
    }
}
