using Microsoft.Extensions.Logging;

namespace FdwReferenceLanguageModels.Anthropic.Tests;

/// <summary>Keeps every line any logger of the factory writes, so a test can prove a thing never appears in a log.</summary>
internal sealed class CapturedLogs : ILoggerProvider
{
    public List<string> Lines { get; } = [];

    public ILoggerFactory Factory() => LoggerFactory.Create(builder => builder.SetMinimumLevel(LogLevel.Trace).AddProvider(this));

    public ILogger CreateLogger(string categoryName) => new CapturingLogger(Lines);

    public void Dispose()
    {
    }

    private sealed class CapturingLogger(List<string> lines) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
            => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => lines.Add(formatter(state, exception));
    }
}
