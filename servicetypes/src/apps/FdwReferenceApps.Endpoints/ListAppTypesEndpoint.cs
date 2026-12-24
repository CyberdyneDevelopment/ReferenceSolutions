using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Apps.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceApps.Endpoints;

/// <summary>Lists the app types with the services each offers (FDW-9994).</summary>
[ExcludeFromCodeCoverage]
public class ListAppTypesEndpoint : ListAppTypesEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="ListAppTypesEndpoint"/> class.</summary>
    /// <param name="logger">The logger.</param>
    public ListAppTypesEndpoint(ILogger<ListAppTypesEndpoint> logger)
        : base(logger)
    {
    }
}
