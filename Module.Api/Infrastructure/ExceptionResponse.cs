namespace Module.Api.Infrastructure;

public sealed class ExceptionResponse(int status, object message)
{
    public int Status { get; } = status;
    public object Message { get; } = message;
}
