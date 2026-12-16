using Kodiak.ContainerTracking.Business.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Kodiak.ContainerTracking.DataAccess.Entities;

namespace Kodiak.ContainerTracking.Api.Infrastructure;

public sealed class ApiExceptionHandler(IProblemDetailsService problems, ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && context.RequestAborted.IsCancellationRequested)
        {
            logger.LogWarning("Request cancelled by client. Path: {Path}; TraceId: {TraceId}", context.Request.Path, context.TraceIdentifier);
            if (!context.Response.HasStarted) context.Response.StatusCode = 499;
            return true;
        }
        var (status, code, detail) = exception switch
        {
            BusinessException e => (e.StatusCode, e.Code, e.Message),
            DbUpdateConcurrencyException e when e.Entries.Any(x => x.Entity is UniqueCodeCounter) =>
                (409, "code_generation_conflict", "Code generation encountered a concurrent change. Please retry."),
            DbUpdateConcurrencyException => (412, "stale_version", "The record changed. Reload it before saving."),
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } } =>
                (409, "duplicate_record", "A record with the same unique values already exists."),
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation } } =>
                (409, "related_record_conflict", "A related record is unavailable or incompatible."),
            _ when IsTransactionConflict(exception) => (409, "concurrent_change", "A concurrent change occurred. Reload and retry."),
            BadHttpRequestException e => (e.StatusCode, "invalid_request", "The request is malformed or exceeds the allowed limits."),
            TimeoutException or OperationCanceledException => (504, "operation_timeout", "The operation timed out. Please retry."),
            _ when IsDatabaseUnavailable(exception) => (503, "database_unavailable", "The database is temporarily unavailable. Please retry shortly."),
            _ => (500, "unexpected_error", "An unexpected error occurred.")
        };
        logger.Log(status >= 500 ? LogLevel.Error : LogLevel.Warning, exception,
            "Request failed. Endpoint: {Endpoint}; Method: {Method}; Path: {Path}; Status: {Status}; Code: {Code}; TraceId: {TraceId}",
            context.GetEndpoint()?.DisplayName, context.Request.Method, context.Request.Path, status, code, context.TraceIdentifier);
        context.Response.StatusCode = status;
        var problem = new ProblemDetails { Status = status, Title = code, Detail = detail,
            Extensions = { ["code"] = code, ["traceId"] = context.TraceIdentifier } };
        var written = await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = problem
        });
        if (!written && !context.Response.HasStarted)
            await context.Response.WriteAsJsonAsync(problem, options: null, contentType: "application/problem+json", cancellationToken: cancellationToken);
        return true;
    }

    private static bool IsDatabaseUnavailable(Exception exception) =>
        exception is NpgsqlException { IsTransient: true }
        || exception.InnerException is not null && IsDatabaseUnavailable(exception.InnerException);

    private static bool IsTransactionConflict(Exception exception) =>
        exception is PostgresException { SqlState: PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected }
        || exception.InnerException is not null && IsTransactionConflict(exception.InnerException);
}
