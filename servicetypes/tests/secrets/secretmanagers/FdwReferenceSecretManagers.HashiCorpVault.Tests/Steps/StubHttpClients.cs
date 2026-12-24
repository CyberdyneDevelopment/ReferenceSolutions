namespace FdwReferenceSecretManagers.HashiCorpVault.Tests.Steps;

/// <summary>Gives out clients that call the stub Vault, and keeps each one with the name it was asked for by.</summary>
internal sealed class StubHttpClients(StubVault vault) : IHttpClientFactory, IDisposable
{
    /// <summary>Gets the clients given out, in order, each with the name it was asked for by.</summary>
    public List<(string Name, HttpClient Client)> Given { get; } = [];

    public HttpClient CreateClient(string name)
    {
        var client = new HttpClient(vault, disposeHandler: false);
        Given.Add((name, client));
        return client;
    }

    public void Dispose()
    {
        foreach (var (_, client) in Given)
            client.Dispose();

        vault.Dispose();
    }
}
