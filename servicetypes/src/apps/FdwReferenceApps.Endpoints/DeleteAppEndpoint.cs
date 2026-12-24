using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Apps;
using Fdw.Services.Apps.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceApps.Endpoints;

/// <summary>Deletes an app (FDW-9994).</summary>
[ExcludeFromCodeCoverage]
public class DeleteAppEndpoint : DeleteAppEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="DeleteAppEndpoint"/> class.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="apps">Reads and writes the apps.</param>
    public DeleteAppEndpoint(ILogger<DeleteAppEndpoint> logger, IAppConfigurationProvider apps)
        : base(logger, apps)
    {
    }
}
