using Microsoft.AspNetCore.Mvc;
using Module.Api.Authorization;
using Module.Domain.Constants;
using Module.Infrastructure.Resilience;

namespace Module.Api.Controllers;

[ApiController]
[Route("api/health")]
public class HealthController(CircuitBreakerRegistry registry) : ControllerBase
{
    public sealed record CircuitBreakersResponse(IReadOnlyList<CircuitBreakerSnapshot> Data);

    [HttpGet("circuit-breakers"), HasPermission(PermissionNames.SystemRead)]
    public CircuitBreakersResponse GetCircuitBreakers() => new(registry.GetStatus());
}
