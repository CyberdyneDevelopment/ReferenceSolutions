using Fdw.Results;
using Fdw.Services.Pipelines.Clients.Abstractions;

namespace FdwReferenceSchedules.Endpoints.Tests;

/// <summary>
/// The job clients a relay test states: the client over the host's default connection sends through the given handler, at the address
/// the ETL host is taken to be at. A relay asks for nothing else.
/// </summary>
internal sealed class StatedJobClients(HttpMessageHandler handler, TimeSpan? timeout = null) : IPipelineJobClientProvider
{
    /// <summary>Gets how many times the client over the host's default connection was asked for.</summary>
    public int DefaultAsked { get; private set; }

    public Task<IGenericResult<HttpClient>> GetDefaultHttpClient(CancellationToken cancellationToken = default)
    {
        DefaultAsked++;
        var client = new HttpClient(handler, disposeHandler: false) { BaseAddress = new Uri("http://etl.test/api/v1/") };
        if (timeout is { } limit)
        {
            client.Timeout = limit;
        }

        return Task.FromResult<IGenericResult<HttpClient>>(GenericResult<HttpClient>.Success(client));
    }

    public Task<IGenericResult<IPipelineJobClient>> Get(string connectionName, CancellationToken cancellationToken = default)
        => throw new NotSupportedException("A relay sends over the host's default connection.");

    public Task<IGenericResult<IPipelineJobClient>> GetDefault(CancellationToken cancellationToken = default)
        => throw new NotSupportedException("A relay sends its own request.");
}
