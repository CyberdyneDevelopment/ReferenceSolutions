namespace FdwReferenceWorkspaces.Endpoints.Tests.Steps;

/// <summary>
/// The last answer the host gave in a scenario, shared by every step class that sends a request (FDW-9140). Reqnroll gives each scenario one instance, so the
/// steps that check the status or a refusal are bound once, in <see cref="HostAnswerSteps"/>, whichever class sent the request.
/// </summary>
public sealed class HostAnswer
{
    /// <summary>Gets or sets the response of the last request; null until a request is sent.</summary>
    public HttpResponseMessage? Response { get; set; }

    /// <summary>Gets or sets the body of the last response.</summary>
    public string Body { get; set; } = string.Empty;
}
