using System.Diagnostics;
using System.Globalization;
using Microsoft.Extensions.Logging;

namespace ListPokerApp.Services;

internal sealed class FileLoggerProvider(IAppDataLocation location, TimeProvider time) : ILoggerProvider
{
    private readonly object sync = new();

    public ILogger CreateLogger(string categoryName) => new FileLogger(this, categoryName);

    public void Dispose()
    {
    }

    private void Append(string category, LogLevel level, string message, Exception? exception)
    {
        var now = time.GetLocalNow();
        var entry = string.Create(CultureInfo.InvariantCulture, $"{now:O} [{level}] {category}: {message}");
        if (exception is not null)
        {
            entry += Environment.NewLine + exception;
        }

        lock (sync)
        {
            try
            {
                var directory = Path.Combine(location.DirectoryPath, "logs");
                Directory.CreateDirectory(directory);
                var filename = string.Create(CultureInfo.InvariantCulture, $"app-{now:yyyy-MM-dd}.log");
                File.AppendAllText(Path.Combine(directory, filename), entry + Environment.NewLine);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Trace.WriteLine(entry);
                Trace.WriteLine(error);
            }
        }
    }

    private sealed class FileLogger(FileLoggerProvider provider, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state,
            Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
            {
                provider.Append(category, logLevel, formatter(state, exception), exception);
            }
        }
    }
}
