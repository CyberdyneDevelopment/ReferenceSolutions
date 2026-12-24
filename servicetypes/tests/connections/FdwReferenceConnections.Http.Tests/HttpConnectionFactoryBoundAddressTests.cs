using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using Fdw.Services.Outbound;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.Http.Tests;

/// <summary>
/// FDW-9244: the client of an Http connection states the connection's own address, so a request whose address is another host's is refused before
/// the connection's headers are sent there. The marker is the client's last header: a header the connection is configured with cannot replace it.
/// </summary>
[ExcludeFromCodeCoverage]
public sealed class HttpConnectionFactoryBoundAddressTests
{
    [Fact]
    [Trait("Priority", "P0")]
    [Trait("Category", "Api")]
    public void TheClientStatesTheConnectionsOwnAddressAndAConfiguredHeaderCannotReplaceIt()
    {
        // Arrange
        var clients = new RecordingClients();
        var factory = new HttpConnectionFactory(
            NullLogger<HttpConnectionFactory>.Instance,
            clients,
            NullLoggerFactory.Instance, new AllowEveryAddress()) { DefaultTimeoutSeconds = 100 };
        var config = new HttpConnectionConfiguration
        {
            AuthenticationType = "None",
            Lifetime = "Scoped",
            Name = "Orders",
            BaseUrl = "https://orders.example:8443/api/v1",
            Protocol = "Rest",
            Headers = new Dictionary<string, string?>
            {
                [OutboundAddressHandlers.BoundAddressHeader] = "https://evil.example:443",
                ["X-Api-Key"] = "k",
            },
        };

        // Act
        var created = factory.Create(config, certificate: null, password: null, apiKey: null);

        // Assert
        created.IsSuccess.ShouldBeTrue();
        clients.Created.Count.ShouldBe(1);
        clients.Created[0].CreatedWith.ShouldBe(HttpConnectionFactory.ClientName);
        clients.Created[0].Client.DefaultRequestHeaders.GetValues(OutboundAddressHandlers.BoundAddressHeader)
            .Single().ShouldBe("https://orders.example:8443");
        clients.Created[0].Client.DefaultRequestHeaders.GetValues("X-Api-Key").Single().ShouldBe("k");
    }

    private sealed class RecordingClients : IHttpClientFactory
    {
        public List<(string CreatedWith, HttpClient Client)> Created { get; } = [];

        public HttpClient CreateClient(string name)
        {
            var client = new HttpClient();
            Created.Add((name, client));
            return client;
        }
    }
}
