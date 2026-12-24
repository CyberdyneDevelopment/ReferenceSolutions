using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Multitenancy.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceAuth.Endpoints;

/// <summary>
/// Endpoint: list the implementations a tenant may be created as (FDW-9989).
/// </summary>
[ExcludeFromCodeCoverage]
public sealed class ListTenantImplementationsEndpoint : ListTenantImplementationsEndpointBase
{
    /// <inheritdoc />
    public ListTenantImplementationsEndpoint(
        ILogger<ListTenantImplementationsEndpoint> logger)
        : base(logger)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Policies("tenants:read");
        Summary(s =>
        {
            s.Summary = "List the tenant implementations";
            s.Description = "Lists each implementation a company may be created as (Normal, System), with what each means. The global company is not offered: there is one.";
        });
        Tags("Tenants");
    }
}
