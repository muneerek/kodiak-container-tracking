using System.Text;

namespace Kodiak.ContainerTracking.Api.Infrastructure;

// One file per local calendar day; UTC offset is included in every timestamp.
public sealed class DailyFileLoggerProvider : ILoggerProvider, ISupportExternalScope
{
    private readonly string directory;
    private readonly object gate = new();
    private IExternalScopeProvider scopes = new LoggerExternalScopeProvider();
    public DailyFileLoggerProvider(string directory)
    {
        this.directory = Path.GetFullPath(directory);
        Directory.CreateDirectory(this.directory);
    }
    public ILogger CreateLogger(string categoryName) => new FileLogger(this, categoryName);
    public void SetScopeProvider(IExternalScopeProvider scopeProvider) => scopes = scopeProvider;
    public void Dispose() { }

    private sealed class FileLogger(DailyFileLoggerProvider owner, string category) : ILogger
    {
        public bool IsEnabled(LogLevel level) => level >= LogLevel.Warning && level != LogLevel.None;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => owner.scopes.Push(state);
        public void Log<TState>(LogLevel level, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(level)) return;
            var now = DateTimeOffset.Now;
            var entry = new StringBuilder().Append($"[{now:yyyy-MM-dd HH:mm:ss.fff zzz}] [{level}] [{category}] [EventId: {eventId}] ").AppendLine(formatter(state, exception));
            owner.scopes.ForEachScope((scope, output) => output.Append("Scope: ").AppendLine(scope?.ToString()), entry);
            if (exception != null) entry.AppendLine(exception.ToString());
            entry.AppendLine();
            try
            {
                lock (owner.gate)
                    File.AppendAllText(Path.Combine(owner.directory, $"errors-{now:yyyy-MM-dd}.txt"), entry.ToString(), new UTF8Encoding(false));
            }
            catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
            {
                // A logging disk failure must not replace the application's original error.
                Console.Error.WriteLine($"File logging failed: {failure.Message}\n{entry}");
            }
        }
    }
}
