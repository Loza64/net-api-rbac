using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Logging.Abstractions;
using Module.Api.Infrastructure;
using Module.Application.Common;
using Polly.CircuitBreaker;
using Polly.Timeout;
using System.Data.Common;
using System.Text.Json;

namespace Module.Test.Unit;

public class GlobalExceptionHandlerTests
{
    private const string OracleMessage = "ORA-00904: \"u\".\"LOCKOUT_UNTIL\": identificador no válido";

    [Fact]
    public async Task Handle_aggregate_app_exceptions_returns_message_array()
    {
        var (status, body) = await HandleAsync(new AggregateException(
            AppException.BadRequest("Error 1"),
            AppException.BadRequest("Error 2")));

        Assert.Equal(StatusCodes.Status400BadRequest, status);
        Assert.Equal(
            new[] { "Error 1", "Error 2" },
            body.GetProperty("message").EnumerateArray().Select(message => message.GetString()));
    }

    [Fact]
    public async Task Production_hides_database_details()
    {
        var (status, body) = await HandleAsync(new FakeDbException(OracleMessage, transient: false));

        Assert.Equal(StatusCodes.Status500InternalServerError, status);
        Assert.Equal("Error interno", body.GetProperty("message").GetString());
        Assert.False(body.TryGetProperty("detail", out _));
        Assert.DoesNotContain("LOCKOUT_UNTIL", body.GetRawText());
        Assert.True(body.TryGetProperty("traceId", out _));
    }

    [Fact]
    public async Task Development_includes_exception_details()
    {
        var (_, body) = await HandleAsync(new FakeDbException(OracleMessage, transient: false), Environments.Development);

        Assert.Equal("Error interno", body.GetProperty("message").GetString());
        Assert.Contains("LOCKOUT_UNTIL", body.GetProperty("detail").GetRawText());
    }

    [Fact]
    public async Task App_exceptions_never_include_details()
    {
        var (status, body) = await HandleAsync(AppException.Conflict("El email ya está en uso."), Environments.Development);

        Assert.Equal(StatusCodes.Status409Conflict, status);
        Assert.False(body.TryGetProperty("detail", out _));
    }

    [Fact]
    public async Task Transient_database_errors_return_service_unavailable()
    {
        var (status, body) = await HandleAsync(new FakeDbException("ORA-12541: TNS:no listener", transient: true));

        Assert.Equal(StatusCodes.Status503ServiceUnavailable, status);
        Assert.DoesNotContain("ORA-", body.GetRawText());
    }

    [Fact]
    public async Task An_open_polly_circuit_returns_service_unavailable()
    {
        var (status, body) = await HandleAsync(new BrokenCircuitException());

        Assert.Equal(StatusCodes.Status503ServiceUnavailable, status);
        Assert.Contains("servicio externo", body.GetProperty("message").GetString());
    }

    [Fact]
    public async Task A_polly_timeout_returns_service_unavailable()
    {
        var (status, _) = await HandleAsync(new TimeoutRejectedException());

        Assert.Equal(StatusCodes.Status503ServiceUnavailable, status);
    }

    [Fact]
    public async Task Concurrency_conflicts_return_conflict()
    {
        var (status, _) = await HandleAsync(new DbUpdateConcurrencyException("row changed"));

        Assert.Equal(StatusCodes.Status409Conflict, status);
    }

    [Fact]
    public async Task Bad_http_requests_keep_their_status_code()
    {
        var (status, body) = await HandleAsync(new BadHttpRequestException("too large", StatusCodes.Status413PayloadTooLarge));

        Assert.Equal(StatusCodes.Status413PayloadTooLarge, status);
        Assert.Equal("La solicitud excede el tamaño máximo permitido.", body.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Client_disconnections_write_no_body()
    {
        using var aborted = new CancellationTokenSource();
        await aborted.CancelAsync();
        var context = new DefaultHttpContext { RequestAborted = aborted.Token };
        await using var responseBody = new MemoryStream();
        context.Response.Body = responseBody;

        await CreateHandler(Environments.Production)
            .TryHandleAsync(context, new OperationCanceledException(), CancellationToken.None);

        Assert.Equal(ErrorResponseWriter.ClientClosedRequest, context.Response.StatusCode);
        Assert.Equal(0, responseBody.Length);
    }

    private static async Task<(int Status, JsonElement Body)> HandleAsync(
        Exception exception, string environment = "Production")
    {
        var context = new DefaultHttpContext();
        await using var responseBody = new MemoryStream();
        context.Response.Body = responseBody;

        await CreateHandler(environment).TryHandleAsync(context, exception, CancellationToken.None);

        responseBody.Position = 0;
        using var document = await JsonDocument.ParseAsync(responseBody);
        return (context.Response.StatusCode, document.RootElement.Clone());
    }

    private static GlobalExceptionHandler CreateHandler(string environment) =>
        new(NullLogger<GlobalExceptionHandler>.Instance, new HostingEnvironment { EnvironmentName = environment });

    private sealed class FakeDbException(string message, bool transient) : DbException(message)
    {
        public override bool IsTransient => transient;
    }
}
