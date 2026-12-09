using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Module.Application.Common;

namespace Module.Api.Infrastructure;

public class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        int status;
        object message;

        if (exception is AggregateException aggregate)
        {
            var innerExceptions = aggregate.Flatten().InnerExceptions;
            if (innerExceptions.Count > 0 && innerExceptions.All(inner => inner is AppException))
            {
                var appExceptions = innerExceptions.Cast<AppException>().ToArray();
                var statuses = appExceptions.Select(app => app.StatusCode).Distinct().ToArray();
                status = statuses.Length == 1 ? statuses[0] : StatusCodes.Status500InternalServerError;
                message = appExceptions.Select(app => app.Message).ToArray();
            }
            else
            {
                logger.LogError(exception, "Unhandled exception");
                status = StatusCodes.Status500InternalServerError;
                message = "Error interno";
            }
        }
        else if (exception is AppException app)
        {
            status = app.StatusCode;
            message = app.Message;
        }
        else
        {
            logger.LogError(exception, "Unhandled exception");
            status = StatusCodes.Status500InternalServerError;
            message = "Error interno";
        }

        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(new ExceptionResponse(status, message), ct);
        return true;
    }
}
