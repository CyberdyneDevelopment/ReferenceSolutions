using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Data.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDataStores.Endpoints;

/// <summary>
/// Check that a data option path resolves at every level and ends at a leaf. (FDW-6339, declared by FDW-6348). The host's closure of the base class from Fdw.Services.Data.Endpoints; it answers
/// RouteNotBuilt until stage 2 builds the route.
/// </summary>
[ExcludeFromCodeCoverage]
public class CheckDataOptionPathEndpoint : CheckDataOptionPathEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="CheckDataOptionPathEndpoint"/> class.</summary>
    /// <param name="logger">The logger.</param>
    public CheckDataOptionPathEndpoint(ILogger<CheckDataOptionPathEndpoint> logger)
        : base(logger)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("DataStores");
    }
}
