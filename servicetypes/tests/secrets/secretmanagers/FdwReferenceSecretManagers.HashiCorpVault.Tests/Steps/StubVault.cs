using System.Net;
using System.Text;

namespace FdwReferenceSecretManagers.HashiCorpVault.Tests.Steps;

/// <summary>Stands for Vault. It answers every read with one value, or never answers.</summary>
/// <remarks>When it never answers, only the client's timeout or the caller's cancel ends the call. Nothing leaves the process.</remarks>
internal sealed class StubVault : HttpMessageHandler
{
    /// <summary>Gets or sets the value every read answers, or null for a Vault that never answers.</summary>
    public string? Value { get; set; }

    /// <summary>Gets what completes when the first request has arrived.</summary>
    public TaskCompletionSource Asked { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Asked.TrySetResult();
        if (Value is null)
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);

        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent($$"""{"data":{"data":{"value":"{{Value}}"} } }""", Encoding.UTF8, "application/json"),
        };
    }
}
