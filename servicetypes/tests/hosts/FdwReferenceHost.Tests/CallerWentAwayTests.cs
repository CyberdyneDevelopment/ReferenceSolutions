using System.Text;
using FdwReferenceHost.Middleware;
using FdwReferenceHost.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Logging;

namespace FdwReferenceHost.Tests;

/// <summary>
/// FDW-8480: when a caller closes the connection or gives up while its request is served, the work in hand ends with the cancel the request carries.
/// The host's outermost handler records that once, below error level, and answers no 500; a real unhandled exception is still a 500 with its reference id.
/// </summary>
/// <remarks>
/// Written as facts, each stating given, when and then: this project cannot take the Reqnroll package until a framework pack of the 1.8 line exists to restore against.
/// </remarks>
[Trait("Category", "CoreFramework")]
public sealed class CallerWentAwayTests
{
    private const int RequestCancelledEvent = 11016;
    private const int UnhandledExceptionEvent = 91000;

    private static readonly SupportContactInfo Support = new() { Email = "support@example.test" };

    [Fact]
    public async Task ARequestItsCallerCancelledIsRecordedOnceAsCancelledAndIsNoServerError()
    {
        // Given a caller that has gone away; when the work ends with the request's own cancel.
        var run = await Run(callerGone: true, async context =>
        {
            await Task.Yield();
            context.RequestAborted.ThrowIfCancellationRequested();
        });

        // Then one Information line says so, no unhandled-exception line is written, and the status is the 499 the request log records, with no body.
        run.Log.Entries.Where(entry => entry.EventId == RequestCancelledEvent).ShouldHaveSingleItem().Level.ShouldBe(LogLevel.Information);
        run.Log.Entries.ShouldNotContain(entry => entry.EventId == UnhandledExceptionEvent);
        run.Context.Response.StatusCode.ShouldBe(StatusCodes.Status499ClientClosedRequest);
        run.Body.Length.ShouldBe(0);
    }

    [Fact]
    public async Task AnUnhandledExceptionIsStillA500WithItsReferenceIdAndItsErrorLine()
    {
        var run = await Run(callerGone: false, _ => throw new InvalidOperationException("a real failure"));

        run.Log.Entries.Where(entry => entry.EventId == UnhandledExceptionEvent).ShouldHaveSingleItem().Level.ShouldBe(LogLevel.Error);
        run.Log.Entries.ShouldNotContain(entry => entry.EventId == RequestCancelledEvent);
        run.Context.Response.StatusCode.ShouldBe(StatusCodes.Status500InternalServerError);
        Encoding.UTF8.GetString(run.Body.ToArray()).ShouldContain(run.Context.TraceIdentifier);
    }

    [Fact]
    public async Task ACancelTheCallerDidNotCauseIsStillA500()
    {
        var run = await Run(callerGone: false, _ => throw new OperationCanceledException("a server-side timeout"));

        run.Log.Entries.Where(entry => entry.EventId == UnhandledExceptionEvent).ShouldHaveSingleItem();
        run.Context.Response.StatusCode.ShouldBe(StatusCodes.Status500InternalServerError);
    }

    [Fact]
    public async Task ACallerThatGoesAwayAfterTheAnswerBeganChangesNoStatus()
    {
        var run = await Run(callerGone: true, async context =>
        {
            await Task.Yield();
            context.RequestAborted.ThrowIfCancellationRequested();
        }, answerBegun: true);

        run.Log.Entries.Where(entry => entry.EventId == RequestCancelledEvent).ShouldHaveSingleItem();
        run.Context.Response.StatusCode.ShouldBe(StatusCodes.Status200OK);
    }

    private static async Task<Outcome> Run(bool callerGone, Func<HttpContext, Task> work, bool answerBegun = false)
    {
        using var aborted = new CancellationTokenSource();
        if (callerGone)
            await aborted.CancelAsync();

        var log = new RecordedLog();
        var body = new MemoryStream();
        var context = new DefaultHttpContext { RequestAborted = aborted.Token };
        context.Response.Body = body;
        if (answerBegun)
            context.Features.Set<IHttpResponseFeature>(new StartedResponse());

        await new GlobalExceptionHandlerMiddleware(work.Invoke, new RecordingLogger<GlobalExceptionHandlerMiddleware>(log), Support).Invoke(context);
        return new Outcome(context, body, log);
    }

    private sealed record Outcome(DefaultHttpContext Context, MemoryStream Body, RecordedLog Log);

    private sealed record Entry(int EventId, LogLevel Level);

    private sealed class RecordedLog
    {
        public List<Entry> Entries { get; } = [];
    }

    private sealed class RecordingLogger<T>(RecordedLog log) : ILogger<T>
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => log.Entries.Add(new Entry(eventId.Id, logLevel));
    }

    // A response whose headers were already sent: the status can no longer change.
    private sealed class StartedResponse : IHttpResponseFeature
    {
        public int StatusCode { get; set; } = StatusCodes.Status200OK;

        public string? ReasonPhrase { get; set; }

        public IHeaderDictionary Headers { get; set; } = new HeaderDictionary();

        public Stream Body { get; set; } = Stream.Null;

        public bool HasStarted => true;

        public void OnStarting(Func<object, Task> callback, object state)
        {
        }

        public void OnCompleted(Func<object, Task> callback, object state)
        {
        }
    }
}
