using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Data.Abstractions;
using Fdw.Services.Data.Abstractions.DataConfigurationRules;
using Fdw.Services.Data.Endpoints;
using Fdw.Services.Multitenancy;
using Fdw.Services.Organizations.Configuration;
using Fdw.Services.Workspaces;
using Microsoft.Extensions.Logging;

namespace FdwReferenceDataStores.Endpoints;

/// <summary>
/// List the organizations or workspaces the caller may own a data option rule in. (FDW-6339, declared by FDW-6348). The host's closure of the base class from Fdw.Services.Data.Endpoints; FDW-6489 built it: it answers
/// through the rule service.
/// </summary>
[ExcludeFromCodeCoverage]
public class ListDataOptionOwnersEndpoint : ListDataOptionOwnersEndpointBase
{
    /// <summary>Initializes a new instance of the <see cref="ListDataOptionOwnersEndpoint"/> class.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="names">The service the route answers through.</param>
    /// <param name="organizations">The service the route answers through.</param>
    /// <param name="workspaces">The service the route answers through.</param>
    /// <param name="workspaceAccess">The service the route answers through.</param>
    public ListDataOptionOwnersEndpoint(ILogger<ListDataOptionOwnersEndpoint> logger, IDataConfigurationRuleNames names, IDomainRecordProvider<OrganizationDomainConfiguration> organizations, IWorkspaceConfigurationProvider workspaces, IWorkspaceAccessPolicy workspaceAccess)
        : base(logger, names, organizations, workspaces, workspaceAccess)
    {
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        Tags("DataStores");
    }
}
