using System.Collections.Concurrent;

using Microsoft.Extensions.Logging;

namespace BookingCalendarApi.IntegrationTests.Infrastructure
{
    /// <summary>Keeps the lines written by <see cref="Clients.ServiceCallLog"/>.</summary>
    public sealed class LogRecorder : ILoggerProvider, ILogger<Clients.ServiceCallLog>
    {
        private readonly ConcurrentQueue<string> _lines = new();

        public IReadOnlyList<string> Lines => _lines.ToArray();

        public ILogger CreateLogger(string categoryName)
            => categoryName == typeof(Clients.ServiceCallLog).FullName ? this : Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => _lines.Enqueue(formatter(state, exception));

        public bool IsEnabled(LogLevel logLevel) => true;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public void Dispose() { }
    }
}
