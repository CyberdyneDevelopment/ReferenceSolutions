using System.Linq;
using Fdw.Results;
using Fdw.Services.Authentication.Abstractions.Results;
using Fdw.Services.Authentication.Abstractions.Steps;
using FdwReferenceAuth.Endpoints.Logging;
using Microsoft.Extensions.Logging;

namespace FdwReferenceAuth.Endpoints;

/// <summary>
/// The failure a route answers with when a flow it ran did not complete, and the two questions the callback asks of one.
/// </summary>
/// <remarks>
/// The run's counterpart to <see cref="FlowSelectionStatus"/>. A flow that refused its caller is 401.
/// A flow that accepted its caller and then could not issue the token or session it earned is this
/// host's fault and says so (500): answering it 401 told a user with correct credentials that they
/// were wrong, and sent whoever read it looking at the password instead of the server (FDW-918). A flow that accepted its caller and found
/// that the caller's sign-ins were ended while the credential was being issued did not refuse them either: it answers 409, and signing in
/// again reads the access as it is now (FDW-8503).
/// </remarks>
internal static class FlowRunStatus
{
    /// <summary>Whether a run failed after accepting its caller, while issuing its token or session.</summary>
    /// <param name="run">The run's result.</param>
    /// <returns><see langword="true"/> when the failure is the host's, not a refusal.</returns>
    internal static bool IsIssuanceFault(IGenericResult run)
        => run.CodeChain.Contains(AuthenticationResultCodes.ByName("IssuanceFailed"));

    /// <summary>Whether a run failed after accepting its caller, because the caller's sign-ins were ended while its credential was issued.</summary>
    /// <param name="run">The run's result.</param>
    /// <returns><see langword="true"/> when the credential was dropped and the caller signs in again.</returns>
    internal static bool IsOvertaken(IGenericResult run)
        => run.CodeChain.Contains(AuthenticationResultCodes.ByName("SignInOvertaken"));

    /// <summary>The failure a route answers when its run did not complete (FDW-8575).</summary>
    /// <param name="run">The run's result: a failure, or a success that is not a completed sign-in.</param>
    /// <param name="logger">The route's logger.</param>
    /// <param name="flowName">The flow that ran.</param>
    /// <returns>
    /// The run's own failure, which carries the code that decides the answer (401 credential refused, 400 none presented, 409 overtaken, 500
    /// issuance fault, and so on); a run that succeeded without completing is the host's fault, a flow configured with a step the route cannot
    /// serve, and answers as an issuance fault.
    /// </returns>
    internal static IGenericResult Failed(IGenericResult<FlowResult> run, ILogger logger, string flowName)
        => run.IsFailure
            ? run
            : GenericResult.Chain(
                AuthenticationResultCodes.ByName("IssuanceFailed"),
                GenericResult.Failure(AuthenticationLog.RunDidNotComplete(logger, flowName)));
}
