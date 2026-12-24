using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Apps;
using Fdw.Services.Apps.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceApps.Endpoints;

/// <summary>Makes an app (FDW-9994).</summary>
[ExcludeFromCodeCoverage]
public class CreateAppEndpoint : CreateAppEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="CreateAppEndpoint"/> class.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="apps">Reads and writes the apps.</param>
    public CreateAppEndpoint(ILogger<CreateAppEndpoint> logger, IAppConfigurationProvider apps)
        : base(logger, apps)
    {
    }
}
