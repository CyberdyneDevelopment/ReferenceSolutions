using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Data.Abstractions.DataOptionRows;
using Fdw.Services.Data.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDataStores.Endpoints;

/// <summary>
/// Changes one option row of a container, only the fields stated (FDW-5664). The host's closure of the base class from Fdw.Services.Data.Endpoints.
/// </summary>
[ExcludeFromCodeCoverage]
public class ChangeDataOptionRowEndpoint : ChangeDataOptionRowEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="ChangeDataOptionRowEndpoint"/> class.</summary>
    /// <param name="rows">The service the route calls.</param>
    /// <param name="logger">The logger.</param>
    public ChangeDataOptionRowEndpoint(IDataOptionRows rows, ILogger<ChangeDataOptionRowEndpoint> logger) : base(logger, rows)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("DataStores");
    }
}
