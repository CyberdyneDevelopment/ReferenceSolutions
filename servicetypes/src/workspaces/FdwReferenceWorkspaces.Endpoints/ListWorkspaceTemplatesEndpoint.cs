using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Logging;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Workspaces;
using Fdw.Services.Workspaces.Endpoints;

namespace FdwReferenceWorkspaces.Endpoints;

/// <summary>Concrete endpoint to list the templates a workspace is made from.</summary>
[ExcludeFromCodeCoverage]
public sealed class ListWorkspaceTemplatesEndpoint : ListWorkspaceTemplatesEndpointBase
{
    /// <inheritdoc />
    public ListWorkspaceTemplatesEndpoint(
        ILogger<ListWorkspaceTemplatesEndpointBase> logger,
        IWorkspaceTemplates templates,
        IAuthenticationContextAccessor authentication)
        : base(logger, templates, authentication)
    {
    }
}
