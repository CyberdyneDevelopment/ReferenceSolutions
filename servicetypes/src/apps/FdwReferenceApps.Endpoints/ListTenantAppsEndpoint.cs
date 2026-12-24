using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Apps;
using Fdw.Services.Apps.Endpoints;

namespace FdwReferenceApps.Endpoints;

/// <summary>Lists the apps with whether a tenant has each (FDW-9996).</summary>
[ExcludeFromCodeCoverage]
public class ListTenantAppsEndpoint : ListTenantAppsEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="ListTenantAppsEndpoint"/> class.</summary>
    /// <param name="access">Reads which apps a tenant has.</param>
    public ListTenantAppsEndpoint(IAppAccessProvider access)
        : base(access)
    {
    }
}
