using System;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Results;
using Fdw.Services.Users;
using Fdw.Services.Users.Endpoints;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using FdwReferenceAuth.Endpoints.Logging;
using Fdw.Web.RestEndpoints.ErrorMapping;

namespace FdwReferenceAuth.Endpoints;

/// <summary>
/// Endpoint to update a user (Admin only).
/// </summary>
[ExcludeFromCodeCoverage]
public class UpdateUserEndpoint : UpdateUserEndpointBase<UpdateUserRequest>
{
    private readonly ILogger<UpdateUserEndpoint> _logger;

    /// <inheritdoc />
    public UpdateUserEndpoint(IUserConfigurationProvider userProvider, ILogger<UpdateUserEndpoint> logger)
        : base(logger, userProvider) {
        _logger = logger ?? Microsoft.Extensions.Logging.Abstractions.NullLogger<UpdateUserEndpoint>.Instance;
    }

    /// <inheritdoc />
    protected override void ConfigureEndpoint()
    {
        // Why: policy moved to UpdateUserEndpointBase.AdminPolicy ("users:delete"), applied by the base's Configure().
        // Re-declaring Policies() here would AND a second requirement onto it, not replace it.
        Summary(s =>
        {
            s.Summary = "Update a user";
            s.Description = "Updates user information. Requires Admin role. Answers 409, and changes nothing, when the user was changed at the same time: send it again.";
        Tags("Users");
        });
    }

    /// <inheritdoc />
    public override async Task HandleAsync(UpdateUserRequest req, CancellationToken ct)
    {
        ApiLog.UpdatingResource(_logger, $"user {req.IdOrName}");

        // Why: handle the not-found path here so callers see 404 + structured envelope instead of
        // the base UpdateUserEndpointBase blanket 500 on every IGenericResult.Failure.
        // Why id or name: {IdOrName} is every users route's parameter, so this one accepts what the others do.
        var userResult = Guid.TryParse(req.IdOrName, out var requestedId)
            ? await UserProvider.Get(requestedId, ct).ConfigureAwait(false)
            : await UserProvider.Get(req.IdOrName, ct).ConfigureAwait(false);
        if (userResult.IsFailure)
        {
            await Send.ResultAsync(ResultHttpStatusMapper.Answer(userResult, HttpContext)).ConfigureAwait(false);
            return;
        }

        if (userResult.Value is null)
        {
            await Send.ResultAsync(ResultHttpStatusMapper.Answer(GenericResult.Failure(FdwReferenceAuthAnswerLog.UpdateUserUserNotFound(_logger, req.IdOrName)), HttpContext)).ConfigureAwait(false);
            return;
        }

        await base.HandleAsync(req, ct);
    }

    // Why: request binds {IdOrName} as string, so the user is found by that id or name. The change is made on the user as stored, never on
    // the copy found here, which may be old: written back whole, it would undo a newer audience, password or lockout (FDW-8366).
    protected override async Task<IGenericResult> Update(UpdateUserRequest request, CancellationToken ct)
    {
        var userResult = Guid.TryParse(request.IdOrName, out var requestedId)
            ? await UserProvider.Get(requestedId, ct).ConfigureAwait(false)
            : await UserProvider.Get(request.IdOrName, ct).ConfigureAwait(false);
        if (userResult.IsFailure)
        {
            return GenericResult.Failure(userResult.Messages.ToArray());
        }

        // Why its own message: a lookup that succeeds with no user carries no message to pass on, and a failure always
        // needs one (FDW-3580).
        if (userResult.Value is null)
        {
            return GenericResult.Failure(ApiLog.ResourceNotFound(_logger, $"user {request.IdOrName}"));
        }

        // Why each member is applied only when supplied: the request is a patch, so an absent Email or
        // IsActive means "leave it", and the validator has already refused a request carrying neither.
        return await UserProvider
            .Change(
                userResult.Value.Id,
                user =>
                {
                    if (request.Email is not null) user.Email = request.Email;
                    if (request.IsActive.HasValue) user.IsActive = request.IsActive.Value;
                    return GenericResult.Success();
                },
                ct)
            .ConfigureAwait(false);
    }
}
