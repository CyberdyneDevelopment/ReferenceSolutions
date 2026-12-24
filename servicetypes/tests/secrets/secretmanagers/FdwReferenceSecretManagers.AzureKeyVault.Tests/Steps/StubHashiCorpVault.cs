using System.Net;
using System.Text;

namespace FdwReferenceSecretManagers.AzureKeyVault.Tests.Steps;

/// <summary>Stands for a HashiCorp Vault: every key-value read answers one value. It also gives out the clients that call it. Nothing leaves the process.</summary>
internal sealed class StubHashiCorpVault : HttpMessageHandler, IHttpClientFactory
{
    /// <summary>Gets or sets the value every read answers.</summary>
    public string Value { get; set; } = "hashicorp-value";

    public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent($$"""{"data":{"data":{"value":"{{Value}}"} } }""", Encoding.UTF8, "application/json"),
        });
}
