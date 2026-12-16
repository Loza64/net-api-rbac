using System.Text.Json.Serialization;

namespace Module.Api.Infrastructure;

public sealed class ExceptionResponse(int status, object message, string? traceId = null, object? detail = null)
{
    public int Status { get; } = status;
    public object Message { get; } = message;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TraceId { get; } = traceId;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public object? Detail { get; } = detail;
}
