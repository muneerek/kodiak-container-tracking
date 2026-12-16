using System.Text.Json;
using Kodiak.ContainerTracking.Api.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace Kodiak.ContainerTracking.Tests;

public sealed class ApiExceptionHandlerTests
{
    [Theory]
    [InlineData("timeout", 504, "operation_timeout")]
    [InlineData("database", 503, "database_unavailable")]
    [InlineData("request", 413, "invalid_request")]
    [InlineData("unknown", 500, "unexpected_error")]
    public async Task Returns_safe_problem_response_even_without_a_matching_writer(string kind, int status, string code)
    {
        Exception exception = kind switch {
            "timeout" => new TimeoutException("private connection details"),
            "database" => new NpgsqlException("private connection details", new IOException("Connection refused")),
            "request" => new BadHttpRequestException("private details", 413),
            _ => new InvalidOperationException("private connection details")
        };
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        context.TraceIdentifier = "test-trace";
        var handler = new ApiExceptionHandler(new NoWriter(), NullLogger<ApiExceptionHandler>.Instance);
        Assert.True(await handler.TryHandleAsync(context, exception, CancellationToken.None));
        Assert.Equal(status, context.Response.StatusCode);
        context.Response.Body.Position = 0;
        using var response = await JsonDocument.ParseAsync(context.Response.Body);
        Assert.Equal(code, response.RootElement.GetProperty("code").GetString());
        Assert.Equal("test-trace", response.RootElement.GetProperty("traceId").GetString());
        Assert.DoesNotContain("private", response.RootElement.ToString());
    }

    [Fact]
    public async Task Client_cancellation_does_not_become_server_error()
    {
        var context = new DefaultHttpContext { RequestAborted = new CancellationToken(true) };
        context.Response.Body = new MemoryStream();
        var handler = new ApiExceptionHandler(new NoWriter(), NullLogger<ApiExceptionHandler>.Instance);
        Assert.True(await handler.TryHandleAsync(context, new OperationCanceledException(), CancellationToken.None));
        Assert.Equal(499, context.Response.StatusCode);
        Assert.Equal(0, context.Response.Body.Length);
    }

    private sealed class NoWriter : IProblemDetailsService
    {
        public ValueTask WriteAsync(ProblemDetailsContext context) => ValueTask.CompletedTask;
        public ValueTask<bool> TryWriteAsync(ProblemDetailsContext context) => ValueTask.FromResult(false);
    }
}
