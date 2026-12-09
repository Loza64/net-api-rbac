using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Module.Infrastructure.Resilience;

namespace Module.Api.Controllers;

[ApiController]
[Route("api/health")]
public class HealthController(CircuitBreakerRegistry registry) : ControllerBase
{
    public sealed record CircuitBreakersResponse(IReadOnlyList<CircuitBreakerSnapshot> Data);

    [AllowAnonymous]
    [HttpGet("circuit-breakers")]
    public CircuitBreakersResponse GetCircuitBreakers() => new(registry.GetStatus());
}
