using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Data.Abstractions.ColumnValues;
using Fdw.Services.Data.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDataStores.Endpoints;

/// <summary>
/// Searches the distinct values of a container column, searched and paged by the store (FDW-5666). The host's closure of the base class from Fdw.Services.Data.Endpoints.
/// </summary>
[ExcludeFromCodeCoverage]
public class ListContainerFieldValuesEndpoint : ListContainerFieldValuesEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="ListContainerFieldValuesEndpoint"/> class.</summary>
    /// <param name="values">The service the route calls.</param>
    /// <param name="logger">The logger.</param>
    public ListContainerFieldValuesEndpoint(IContainerColumnValues values, ILogger<ListContainerFieldValuesEndpoint> logger) : base(logger, values)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("DataStores");
    }
}
