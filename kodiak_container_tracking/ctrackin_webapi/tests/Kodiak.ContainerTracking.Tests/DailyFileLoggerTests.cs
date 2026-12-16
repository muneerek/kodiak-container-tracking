using Kodiak.ContainerTracking.Api.Infrastructure;
using Microsoft.Extensions.Logging;

namespace Kodiak.ContainerTracking.Tests;

public sealed class DailyFileLoggerTests
{
    [Fact]
    public void Creates_daily_text_log_with_exception_location_and_scope_under_concurrent_writes()
    {
        var folder = Path.Combine(Path.GetTempPath(), "kodiak-logs-" + Guid.NewGuid());
        try
        {
            using var provider = new DailyFileLoggerProvider(folder);
            var logger = provider.CreateLogger("EmployeesController");
            logger.LogInformation("Should not appear");
            Parallel.For(0, 20, index => {
                using var scope = logger.BeginScope("TraceId: test-request");
                logger.LogError(new InvalidOperationException("Database unavailable", new IOException("Connection refused")), "Failure {Index}", index);
            });
            var files = Directory.GetFiles(folder, "errors-????-??-??.txt");
            Assert.NotEmpty(files);
            var text = string.Concat(files.Select(File.ReadAllText));
            Assert.Equal(20, text.Split("[Error]").Length - 1);
            Assert.Contains("EmployeesController", text);
            Assert.Contains("TraceId: test-request", text);
            Assert.Contains("System.InvalidOperationException: Database unavailable", text);
            Assert.Contains("System.IO.IOException: Connection refused", text);
            Assert.Matches(@"\[\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}\.\d{3} [+-]\d{2}:\d{2}\]", text);
            Assert.DoesNotContain("Should not appear", text);
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }
}
