using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Apps;
using Fdw.Services.Apps.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceApps.Endpoints;

/// <summary>Changes an app (FDW-9994).</summary>
[ExcludeFromCodeCoverage]
public class UpdateAppEndpoint : UpdateAppEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="UpdateAppEndpoint"/> class.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="apps">Reads and writes the apps.</param>
    public UpdateAppEndpoint(ILogger<UpdateAppEndpoint> logger, IAppConfigurationProvider apps)
        : base(logger, apps)
    {
    }
}
