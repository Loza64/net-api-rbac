namespace Module.Api.Infrastructure;

public static class ErrorResponseWriter
{
    public const int ClientClosedRequest = 499;

    public static Task WriteAsync(HttpContext context, int status, object? message = null, object? detail = null)
    {
        if (context.Response.HasStarted || context.RequestAborted.IsCancellationRequested)
            return Task.CompletedTask;

        context.Response.StatusCode = status;
        return context.Response.WriteAsJsonAsync(
            new ExceptionResponse(status, message ?? DefaultMessage(status), context.TraceIdentifier, detail));
    }

    public static string DefaultMessage(int status) => status switch
    {
        StatusCodes.Status400BadRequest => "Solicitud inválida.",
        StatusCodes.Status401Unauthorized => "Debes iniciar sesión.",
        StatusCodes.Status403Forbidden => "No tienes permiso para realizar esta acción.",
        StatusCodes.Status404NotFound => "El recurso solicitado no existe.",
        StatusCodes.Status405MethodNotAllowed => "Método HTTP no permitido para este recurso.",
        StatusCodes.Status406NotAcceptable => "El formato de respuesta solicitado no está disponible.",
        StatusCodes.Status408RequestTimeout => "La solicitud tardó demasiado en enviarse.",
        StatusCodes.Status409Conflict => "La solicitud entra en conflicto con el estado actual del recurso.",
        StatusCodes.Status411LengthRequired => "La solicitud debe indicar su tamaño.",
        StatusCodes.Status413PayloadTooLarge => "La solicitud excede el tamaño máximo permitido.",
        StatusCodes.Status414UriTooLong => "La URL de la solicitud es demasiado larga.",
        StatusCodes.Status415UnsupportedMediaType => "Tipo de contenido no soportado.",
        StatusCodes.Status422UnprocessableEntity => "La solicitud no se pudo procesar.",
        StatusCodes.Status429TooManyRequests => "Demasiadas solicitudes. Intenta de nuevo en un momento.",
        StatusCodes.Status431RequestHeaderFieldsTooLarge => "Los encabezados de la solicitud son demasiado grandes.",
        StatusCodes.Status501NotImplemented => "Funcionalidad no implementada.",
        StatusCodes.Status502BadGateway => "Un servicio externo respondió con un error.",
        StatusCodes.Status503ServiceUnavailable => "Servicio no disponible. Intenta de nuevo más tarde.",
        StatusCodes.Status504GatewayTimeout => "El servicio tardó demasiado en responder.",
        >= 500 => "Error interno",
        _ => "Solicitud inválida."
    };
}
