using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Data.Abstractions.DataOptionRows;
using Fdw.Services.Data.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDataStores.Endpoints;

/// <summary>
/// Adds several option rows to a container, all or none (FDW-5664). The host's closure of the base class from Fdw.Services.Data.Endpoints.
/// </summary>
[ExcludeFromCodeCoverage]
public class AddDataOptionRowsEndpoint : AddDataOptionRowsEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="AddDataOptionRowsEndpoint"/> class.</summary>
    /// <param name="rows">The service the route calls.</param>
    /// <param name="logger">The logger.</param>
    public AddDataOptionRowsEndpoint(IDataOptionRows rows, ILogger<AddDataOptionRowsEndpoint> logger) : base(logger, rows)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("DataStores");
    }
}
