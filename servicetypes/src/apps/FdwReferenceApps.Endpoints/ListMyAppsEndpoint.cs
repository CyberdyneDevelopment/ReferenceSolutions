using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Apps;
using Fdw.Services.Apps.Endpoints;

namespace FdwReferenceApps.Endpoints;

/// <summary>Lists the apps the signed-in person has (FDW-9997).</summary>
[ExcludeFromCodeCoverage]
public class ListMyAppsEndpoint : ListMyAppsEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="ListMyAppsEndpoint"/> class.</summary>
    /// <param name="access">Reads which apps the caller has.</param>
    public ListMyAppsEndpoint(IAppAccessProvider access)
        : base(access)
    {
    }
}
