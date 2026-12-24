using FastEndpoints;

namespace FdwReferenceAuth.Endpoints.Tests.Steps;

/// <summary>
/// The pre-processor of <see cref="HostEndpointCheck"/> (FDW-9707): on a call no earlier check has answered, it marks the response with
/// <see cref="Header"/>, so a scenario reads that the host's own check ran, and ran after FDW's.
/// </summary>
public sealed class HostCheckPreProcessor : IGlobalPreProcessor
{
    /// <summary>The response header the check sets on a call it sees unanswered.</summary>
    public const string Header = "X-Host-Endpoint-Check";

    /// <inheritdoc />
    public Task PreProcessAsync(IPreProcessorContext context, CancellationToken ct)
    {
        if (!context.HttpContext.ResponseStarted())
        {
            context.HttpContext.Response.Headers[Header] = "ran";
        }

        return Task.CompletedTask;
    }
}
