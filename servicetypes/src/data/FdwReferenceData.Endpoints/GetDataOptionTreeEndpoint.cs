using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Data.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDataStores.Endpoints;

/// <summary>
/// Get every data option family and level from the DataTools root down. (FDW-6339, declared by FDW-6348). The host's closure of the base class from Fdw.Services.Data.Endpoints; it answers
/// RouteNotBuilt until stage 2 builds the route.
/// </summary>
[ExcludeFromCodeCoverage]
public class GetDataOptionTreeEndpoint : GetDataOptionTreeEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="GetDataOptionTreeEndpoint"/> class.</summary>
    /// <param name="logger">The logger.</param>
    public GetDataOptionTreeEndpoint(ILogger<GetDataOptionTreeEndpoint> logger)
        : base(logger)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("DataStores");
    }
}
