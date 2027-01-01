using Microsoft.AspNetCore.Mvc;
using Module.Api.Authorization;
using Module.Domain.Constants;
using Module.Infrastructure.Resilience;

namespace Module.Api.Controllers;

[ApiController]
[Route("api/health")]
public class HealthController(PollyCircuitStates circuits) : ControllerBase
{
    public sealed record PollyCircuitsResponse(IReadOnlyList<PollyCircuitSnapshot> Data);

    [HttpGet("polly"), HasPermission(PermissionNames.SystemRead)]
    public PollyCircuitsResponse GetPollyCircuits() => new(circuits.GetStatus());
}
