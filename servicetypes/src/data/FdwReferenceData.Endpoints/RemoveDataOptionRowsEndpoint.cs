using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Data.Abstractions.DataOptionRows;
using Fdw.Services.Data.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDataStores.Endpoints;

/// <summary>
/// Removes several option rows of a container by id, all or none (FDW-5664). The host's closure of the base class from Fdw.Services.Data.Endpoints.
/// </summary>
[ExcludeFromCodeCoverage]
public class RemoveDataOptionRowsEndpoint : RemoveDataOptionRowsEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="RemoveDataOptionRowsEndpoint"/> class.</summary>
    /// <param name="rows">The service the route calls.</param>
    /// <param name="logger">The logger.</param>
    public RemoveDataOptionRowsEndpoint(IDataOptionRows rows, ILogger<RemoveDataOptionRowsEndpoint> logger) : base(logger, rows)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("DataStores");
    }
}
