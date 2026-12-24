using System.Net;
using System.Text;

namespace FdwReferenceLanguageModels.Anthropic.Tests;

/// <summary>
/// The fake transport: an HTTP handler that answers every request with what the test scripted and keeps what was sent. No socket opens, so no test
/// reaches the real API.
/// </summary>
internal sealed class FakeAnthropicHandler : HttpMessageHandler
{
    private readonly Queue<HttpResponseMessage> _responses = new();

    public List<string> RequestBodies { get; } = [];

    /// <summary>The credential of each request: the SDK sends the API key as <c>Authorization: Bearer</c>.</summary>
    public List<string?> ApiKeysSent { get; } = [];

    public int Calls => RequestBodies.Count;

    public FakeAnthropicHandler Replies(string json)
    {
        _responses.Enqueue(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") });
        return this;
    }

    public FakeAnthropicHandler Streams(string serverSentEvents)
    {
        _responses.Enqueue(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(serverSentEvents, Encoding.UTF8, "text/event-stream") });
        return this;
    }

    public FakeAnthropicHandler Fails(HttpStatusCode status, string errorType)
    {
        var body = $"{{\"type\":\"error\",\"error\":{{\"type\":\"{errorType}\",\"message\":\"scripted\"}}}}";
        var response = new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        response.Headers.Add("x-should-retry", "false");
        _responses.Enqueue(response);
        return this;
    }

    public HttpClient Client() => new(this, disposeHandler: false);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        RequestBodies.Add(request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken));
        ApiKeysSent.Add(request.Headers.Authorization?.Parameter);
        return _responses.Dequeue();
    }
}
