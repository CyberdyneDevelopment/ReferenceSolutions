using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Configuration;
using Fdw.Results;
using Fdw.Services.Connections.Http.Abstractions;
using Fdw.Services.Connections.Http.Abstractions.OptionTypes.HttpProtocolOptions;
using Fdw.Services.Connections.Http.Abstractions.Results;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace FdwReferenceConnections.Http.Tests;

/// <summary>
/// FDW-8836: a connection test that the endpoint answers with a failure status fails with HttpErrorResponse and writes a log line when it
/// fails, as the health probe does, so a person who pressed Test and saw a failure finds a line in the journal. The line is the failure's
/// own, written through its code at the code's severity (FDW-9406), so it is asserted at the level the code states and not at one the test picks.
/// </summary>
public sealed class HttpConnectionTestConnectionLogsTests
{
    [Theory]
    [InlineData(HttpStatusCode.Forbidden, "403", "Forbidden")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "503", "Service Unavailable")]
    public async Task AFailureStatusFailsTheTestAndWritesALogLine(HttpStatusCode status, string number, string reason)
    {
        var logger = new LinesLogger();

        var tested = await Connection(logger, status).TestConnection(TestContext.Current.CancellationToken);

        tested.IsFailure.ShouldBeTrue();
        tested.CurrentMessage!.ShouldContain($"HTTP {number}");
        var level = HttpResultCodes.ByName("HttpErrorResponse").LogLevel;
        // The connection's constructor writes its own Information line; the failure's is the one at the code's level.
        var line = logger.Lines.Where(l => l.StartsWith($"{level}:", StringComparison.Ordinal)).ShouldHaveSingleItem();
        line.ShouldStartWith($"{level}: HTTP {number}: {reason}");
    }

    [Fact]
    public async Task ASuccessStatusPassesTheTestAndWritesNoFailureLine()
    {
        var logger = new LinesLogger();

        var tested = await Connection(logger, HttpStatusCode.OK).TestConnection(TestContext.Current.CancellationToken);

        tested.IsSuccess.ShouldBeTrue(tested.CurrentMessage);
        var level = HttpResultCodes.ByName("HttpErrorResponse").LogLevel;
        logger.Lines.ShouldNotContain(line => line.StartsWith($"{level}:", StringComparison.Ordinal));
    }

    private static HttpConnection Connection(ILogger<HttpConnection> logger, HttpStatusCode status)
    {
        var protocol = new Mock<IHttpProtocol>();
        protocol.Setup(p => p.Name).Returns("Rest");
        var configuration = new HttpConnectionConfiguration
        {
            Name = "Remote",
            Protocol = "Rest",
            AuthenticationType = "None",
            Lifetime = "Scoped",
            BaseUrl = "http://remote.test/api/",
        };
        var client = new HttpClient(new Answers(status)) { BaseAddress = new System.Uri("http://remote.test/api/") };
        var context = new HttpProtocolContext(new Mock<IGenericConfiguration>().Object, NullLoggerFactory.Instance, null, null, null);
        return new HttpConnection(logger, configuration, client, protocol.Object, context);
    }

    private sealed class Answers(HttpStatusCode status) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(status) { RequestMessage = request });
    }

    private sealed class LinesLogger : ILogger<HttpConnection>
    {
        public List<string> Lines { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Lines.Add($"{logLevel}: {formatter(state, exception)}");
    }
}
