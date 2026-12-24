using System;
using System.Collections.Generic;
using System.Net.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.Http.Tests;

/// <summary>
/// FDW-9403: a connection whose AuthenticationType no security type answers to is refused, and the refusal writes its own log line.
/// It used to be made with no logger, so a misspelling (Bearr) was refused without a word in the log.
/// </summary>
[ExcludeFromCodeCoverage]
public sealed class HttpConnectionFactoryUnknownSecurityTypeTests
{
    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Api")]
    public void AnAuthenticationTypeNoSecurityTypeAnswersToIsRefusedAndWritesALine()
    {
        // Arrange
        var logger = new LineLogger();
        var factory = new HttpConnectionFactory(logger, new NoClients(), NullLoggerFactory.Instance, new AllowEveryAddress()) { DefaultTimeoutSeconds = 100 };
        var config = new HttpConnectionConfiguration
        {
            Protocol = "Rest",
            Lifetime = "Scoped",
            BaseUrl = "http://youtrack.example/api/",
            AuthenticationType = "Bearr",
            AdditionalProperties = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        };

        // Act
        var required = factory.RequiredSecrets(config);

        // Assert
        required.IsSuccess.ShouldBeFalse();
        logger.Lines.ShouldContain(line => line.Contains("Bearr", StringComparison.Ordinal));
    }

    /// <summary>Keeps each line the factory writes, so the test can read what the log says.</summary>
    private sealed class LineLogger : ILogger<HttpConnectionFactory>
    {
        public List<string> Lines { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Lines.Add(formatter(state, exception));
    }

    private sealed class NoClients : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => throw new InvalidOperationException("no client is made for a refused connection");
    }
}
