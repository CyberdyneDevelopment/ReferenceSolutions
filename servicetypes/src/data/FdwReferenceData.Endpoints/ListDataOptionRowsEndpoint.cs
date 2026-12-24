using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Data.Abstractions.DataOptionRows;
using Fdw.Services.Data.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDataStores.Endpoints;

/// <summary>
/// Lists the option rows of a container, one store-paged page (FDW-5664). The host's closure of the base class from Fdw.Services.Data.Endpoints.
/// </summary>
[ExcludeFromCodeCoverage]
public class ListDataOptionRowsEndpoint : ListDataOptionRowsEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="ListDataOptionRowsEndpoint"/> class.</summary>
    /// <param name="rows">The service the route calls.</param>
    /// <param name="logger">The logger.</param>
    public ListDataOptionRowsEndpoint(IDataOptionRows rows, ILogger<ListDataOptionRowsEndpoint> logger) : base(logger, rows)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("DataStores");
    }
}
