using Microsoft.Extensions.Logging;

namespace FdwReferenceSecretManagers.AzureKeyVault.Tests.Steps;

/// <summary>Keeps every log line a scenario causes, at every level, with any exception's text.</summary>
/// <typeparam name="T">The type the logger is for.</typeparam>
internal sealed class CapturingLogger<T>(List<string> lines) : ILogger<T>
{
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        => lines.Add($"{eventId.Id} {formatter(state, exception)} {exception}");
}
