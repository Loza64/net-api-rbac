using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Module.Application.Common;
using Polly.CircuitBreaker;
using Polly.Timeout;
using System.Data.Common;

namespace Module.Api.Infrastructure;

public class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger, IHostEnvironment environment)
    : IExceptionHandler
{
    private const string DatabaseUnavailable =
        "La base de datos no está disponible en este momento. Intenta de nuevo más tarde.";

    private const string ExternalServiceUnavailable =
        "Un servicio externo no está disponible en este momento. Intenta de nuevo en unos segundos.";

    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        if (exception is OperationCanceledException && context.RequestAborted.IsCancellationRequested)
        {
            logger.LogInformation("Solicitud cancelada por el cliente: {Method} {Path}",
                context.Request.Method, context.Request.Path);
            context.Response.StatusCode = ErrorResponseWriter.ClientClosedRequest;
            return true;
        }

        var (status, message, expected) = Map(exception);

        if (status >= StatusCodes.Status500InternalServerError)
            logger.LogError(exception, "Error {Status} en {Method} {Path}",
                status, context.Request.Method, context.Request.Path);
        else if (!expected)
            logger.LogWarning(exception, "Error {Status} en {Method} {Path}",
                status, context.Request.Method, context.Request.Path);

        var detail = environment.IsDevelopment() && !expected ? Describe(exception) : null;
        await ErrorResponseWriter.WriteAsync(context, status, message, detail);
        return true;
    }

    private static (int Status, object Message, bool Expected) Map(Exception exception)
    {
        if (exception is AggregateException aggregate)
        {
            var inner = aggregate.Flatten().InnerExceptions;
            if (inner.Count > 0 && inner.All(e => e is AppException))
            {
                var apps = inner.Cast<AppException>().ToArray();
                var statuses = apps.Select(app => app.StatusCode).Distinct().ToArray();
                var status = statuses.Length == 1 ? statuses[0] : StatusCodes.Status500InternalServerError;
                return (status, apps.Select(app => app.Message).ToArray(), true);
            }
            if (inner.Count == 1)
                return Map(inner[0]);
        }

        return exception switch
        {
            AppException app => (app.StatusCode, app.Message, true),
            BadHttpRequestException bad => (bad.StatusCode, ErrorResponseWriter.DefaultMessage(bad.StatusCode), false),
            DbUpdateConcurrencyException => (StatusCodes.Status409Conflict,
                "El registro fue modificado o eliminado por otra operación. Recarga los datos e intenta de nuevo.", false),
            DbUpdateException { InnerException: DbException { IsTransient: true } } =>
                (StatusCodes.Status503ServiceUnavailable, DatabaseUnavailable, false),
            DbUpdateException => (StatusCodes.Status409Conflict,
                "No se pudo guardar porque entra en conflicto con otros datos existentes.", false),
            RetryLimitExceededException => (StatusCodes.Status503ServiceUnavailable, DatabaseUnavailable, false),
            DbException { IsTransient: true } => (StatusCodes.Status503ServiceUnavailable, DatabaseUnavailable, false),
            BrokenCircuitException => (StatusCodes.Status503ServiceUnavailable, ExternalServiceUnavailable, false),
            TimeoutRejectedException => (StatusCodes.Status503ServiceUnavailable, ExternalServiceUnavailable, false),
            TimeoutException => (StatusCodes.Status504GatewayTimeout,
                ErrorResponseWriter.DefaultMessage(StatusCodes.Status504GatewayTimeout), false),
            NotImplementedException => (StatusCodes.Status501NotImplemented,
                ErrorResponseWriter.DefaultMessage(StatusCodes.Status501NotImplemented), false),
            _ => (StatusCodes.Status500InternalServerError, "Error interno", false)
        };
    }

    private static object Describe(Exception exception)
    {
        var chain = new List<object>();
        for (var current = exception; current is not null; current = current.InnerException)
            chain.Add(new { type = current.GetType().FullName, message = current.Message });

        return new { exceptions = chain, stackTrace = exception.StackTrace };
    }
}
