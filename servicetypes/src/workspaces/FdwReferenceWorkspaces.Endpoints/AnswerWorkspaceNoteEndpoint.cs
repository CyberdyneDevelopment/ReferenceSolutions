using System.Diagnostics.CodeAnalysis;
using Fdw.Services.Authentication.Abstractions.Security;
using Fdw.Services.Users;
using Fdw.Services.Workspaces;
using Fdw.Services.Workspaces.Endpoints;
using Microsoft.Extensions.Logging;

namespace FdwReferenceWorkspaces.Endpoints;

/// <summary>Concrete endpoint to mark a question in a workspace answered, or open it again.</summary>
/// <remarks>
/// Behaviour lives entirely in the base. This exists so the endpoint has a declared type for its
/// <c>[TypeOption]</c> to name — auto-discovery is off, so a base with no declared concrete
/// compiles and returns 404.
/// </remarks>
[ExcludeFromCodeCoverage]
public sealed class AnswerWorkspaceNoteEndpoint : AnswerWorkspaceNoteEndpointBase
{
    /// <inheritdoc />
    public AnswerWorkspaceNoteEndpoint(
        ILogger<AnswerWorkspaceNoteEndpointBase> logger,
        IWorkspaceConfigurationProvider workspaces,
        INoteConfigurationProvider notes,
        IUserConfigurationProvider users,
        IAuthenticationContextAccessor authContext,
        IWorkspaceSubjectLabels labels,
        IWorkspaceAccessPolicy access)
        : base(logger, workspaces, notes, users, authContext, labels, access)
    {
    }
}
