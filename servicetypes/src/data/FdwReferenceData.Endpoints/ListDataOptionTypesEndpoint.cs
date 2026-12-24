using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Data.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDataStores.Endpoints;

/// <summary>
/// Lists the data option types and their options (FDW-5665). The host's closure of the base class from Fdw.Services.Data.Endpoints.
/// </summary>
[ExcludeFromCodeCoverage]
public class ListDataOptionTypesEndpoint : ListDataOptionTypesEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="ListDataOptionTypesEndpoint"/> class.</summary>
    /// <param name="logger">The logger.</param>
    public ListDataOptionTypesEndpoint(ILogger<ListDataOptionTypesEndpoint> logger) : base(logger)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("DataStores");
    }
}
