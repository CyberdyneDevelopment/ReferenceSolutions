using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Apps;
using Fdw.Services.Apps.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceApps.Endpoints;

/// <summary>Reads one app by its name or its slug (FDW-9994).</summary>
[ExcludeFromCodeCoverage]
public class GetAppEndpoint : GetAppEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="GetAppEndpoint"/> class.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="apps">Reads and writes the apps.</param>
    public GetAppEndpoint(ILogger<GetAppEndpoint> logger, IAppConfigurationProvider apps)
        : base(logger, apps)
    {
    }
}
