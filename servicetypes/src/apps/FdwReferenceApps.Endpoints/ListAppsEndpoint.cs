using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Apps;
using Fdw.Services.Apps.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceApps.Endpoints;

/// <summary>Lists the apps the caller can see (FDW-9994).</summary>
[ExcludeFromCodeCoverage]
public class ListAppsEndpoint : ListAppsEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="ListAppsEndpoint"/> class.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="apps">Reads and writes the apps.</param>
    public ListAppsEndpoint(ILogger<ListAppsEndpoint> logger, IAppConfigurationProvider apps)
        : base(logger, apps)
    {
    }
}
