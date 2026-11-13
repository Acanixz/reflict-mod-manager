using Microsoft.Extensions.Logging;
using System;
using System.IO;
using System.Text;

namespace reflict_mod_manager.Services
{
    /// <summary>
    /// Service that provides loggers to write to a file
    /// on a daily basis, with a new file created for each day.
    /// </summary>
    public sealed class FileLoggerProvider(string logsFolderPath) : ILoggerProvider
    {
        private readonly object _writeLock = new();

        public ILogger CreateLogger(string categoryName) => new FileLogger(this, categoryName);

        public void Dispose() { }

        private void Write(string entry)
        {
            lock (_writeLock)
            {
                try
                {
                    Directory.CreateDirectory(logsFolderPath);
                    File.AppendAllText(Path.Combine(logsFolderPath, $"Reflict-{DateTime.Now:yyyy-MM-dd}.log"), entry);
                }
                // A log that can't be written must never take the app down with it.
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        private class FileLogger(FileLoggerProvider provider, string categoryName) : ILogger
        {
            // "reflict_mod_manager.Services.CompilationService" -> "CompilationService"
            private readonly string _shortCategoryName = categoryName[(categoryName.LastIndexOf('.') + 1)..];

            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                if (!IsEnabled(logLevel))
                    return;

                var entry = new StringBuilder()
                    .AppendLine($"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{LevelLabel(logLevel)}] {_shortCategoryName}: {formatter(state, exception)}");

                if (exception is not null)
                    entry.AppendLine(exception.ToString());

                provider.Write(entry.ToString());
            }

            private static string LevelLabel(LogLevel logLevel) => logLevel switch
            {
                LogLevel.Information => "INFO",
                LogLevel.Warning => "WARN",
                LogLevel.Error => "ERROR",
                LogLevel.Critical => "FATAL",
                _ => logLevel.ToString().ToUpperInvariant()
            };
        }
    }
}
