using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Apps;
using Fdw.Services.Apps.Endpoints;

namespace FdwReferenceApps.Endpoints;

/// <summary>Lists the apps an organization's tenant has, with whether the organization has each (FDW-9997).</summary>
[ExcludeFromCodeCoverage]
public class ListOrganizationAppsEndpoint : ListOrganizationAppsEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="ListOrganizationAppsEndpoint"/> class.</summary>
    /// <param name="access">Reads which apps an organization has.</param>
    public ListOrganizationAppsEndpoint(IAppAccessProvider access)
        : base(access)
    {
    }
}
