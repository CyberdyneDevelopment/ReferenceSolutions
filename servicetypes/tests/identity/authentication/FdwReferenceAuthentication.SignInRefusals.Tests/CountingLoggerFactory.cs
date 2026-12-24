using Microsoft.Extensions.Logging;

namespace FdwReferenceAuthentication.SignInRefusals.Tests;

/// <summary>
/// A logger factory whose every logger writes to one list, so a test can count the lines a sign-in step wrote and read each one
/// (FDW-9079: one refused sign-in writes exactly one line).
/// </summary>
internal sealed class CountingLoggerFactory : ILoggerFactory
{
    /// <summary>Every line written, in order.</summary>
    public List<WrittenLine> Lines { get; } = [];

    public ILogger CreateLogger(string categoryName) => new Writer(Lines);

    public void AddProvider(ILoggerProvider provider)
    {
    }

    public void Dispose()
    {
    }

    internal sealed record WrittenLine(LogLevel Level, EventId EventId, string Message);

    private sealed class Writer(List<WrittenLine> lines) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => lines.Add(new WrittenLine(logLevel, eventId, formatter(state, exception)));
    }
}
