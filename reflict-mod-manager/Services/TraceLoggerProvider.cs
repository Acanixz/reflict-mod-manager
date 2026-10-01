using Microsoft.Extensions.Logging;
using System;
using System.Diagnostics;

namespace reflict_mod_manager.Services
{
    /// <summary>
    /// Minimal <see cref="ILoggerProvider"/> that writes to <see cref="Trace"/>, the same sink
    /// Avalonia logs to via <c>.LogToTrace()</c> in Program.cs.
    /// </summary>
    public class TraceLoggerProvider : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new TraceLogger(categoryName);

        public void Dispose() { }

        private class TraceLogger(string categoryName) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                if (!IsEnabled(logLevel))
                    return;

                Trace.WriteLine($"[{logLevel}] {categoryName}: {formatter(state, exception)}");
                if (exception is not null)
                    Trace.WriteLine(exception);
            }
        }
    }
}
