using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Module.Api.Infrastructure;
using Module.Application.Common;

namespace Module.Test.Unit;

public class GlobalExceptionHandlerTests
{
    [Fact]
    public async Task Handle_aggregate_app_exceptions_returns_message_array()
    {
        var handler = new GlobalExceptionHandler(NullLogger<GlobalExceptionHandler>.Instance);
        var context = new DefaultHttpContext();
        await using var responseBody = new MemoryStream();
        context.Response.Body = responseBody;
        var exception = new AggregateException(
            AppException.BadRequest("Error 1"),
            AppException.BadRequest("Error 2"));

        await handler.TryHandleAsync(context, exception, CancellationToken.None);

        Assert.Equal(StatusCodes.Status400BadRequest, context.Response.StatusCode);
        responseBody.Position = 0;
        using var response = await JsonDocument.ParseAsync(responseBody);
        Assert.Equal(
            new[] { "Error 1", "Error 2" },
            response.RootElement.GetProperty("message").EnumerateArray()
                .Select(message => message.GetString()));
    }
}
