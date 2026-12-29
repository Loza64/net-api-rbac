using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Module.Api.Auth;
using Module.Api.Authorization;
using Module.Api.Infrastructure;
using Module.Application.Common;
using Module.Application.Contracts.Auth;
using Module.Application.Contracts.Common;
using Module.Application.Contracts.Profile;
using Module.Application.Services;

namespace Module.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(IAuthService auth, IProfileService profile, RefreshCookie refreshCookie) : ControllerBase
{
    [AllowAnonymous, EnableRateLimiting(RateLimitPolicies.Auth)]
    [HttpPost("login")]
    public async Task<SessionResponse> Login(LoginRequest request, CancellationToken ct) =>
        StartSession(await auth.LoginAsync(request, ct));

    [AllowAnonymous, EnableRateLimiting(RateLimitPolicies.Auth)]
    [HttpPost("signup")]
    public async Task<ActionResult<SessionResponse>> Register(RegisterRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, StartSession(await auth.RegisterAsync(request, ct)));

    [AllowAnonymous, EnableRateLimiting(RateLimitPolicies.Session)]
    [HttpPost("refresh")]
    public async Task<ActionResult<AccessTokenResponse>> Refresh(CancellationToken ct)
    {
        var refreshToken = refreshCookie.Read(Request);
        if (refreshToken is null)
            return EndSession(AppException.Unauthorized("No hay una sesión activa."));

        try
        {
            var session = await auth.RefreshAsync(new RefreshRequest(refreshToken), ct);
            refreshCookie.Write(Response, session.RefreshToken);
            return new AccessTokenResponse(session.Token);
        }
        catch (AppException ex) when (ex.StatusCode is StatusCodes.Status401Unauthorized or StatusCodes.Status403Forbidden)
        {
            return EndSession(ex);
        }
    }

    [AllowAnonymous, EnableRateLimiting(RateLimitPolicies.Session)]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        var refreshToken = refreshCookie.Read(Request);
        if (refreshToken is not null)
            await auth.LogoutAsync(new LogoutRequest(refreshToken), ct);

        refreshCookie.Delete(Response);
        return NoContent();
    }

    [Authorize]
    [HttpGet("profile")]
    public Task<ProfileResponse> GetProfile(CancellationToken ct) =>
        profile.GetAsync(User.GetUserId(), ct);

    [Authorize]
    [HttpPatch("profile")]
    public Task<ProfileResponse> UpdateProfile(UpdateProfileRequest request, CancellationToken ct) =>
        profile.UpdateAsync(User.GetUserId(), request, ct);

    [Authorize]
    [HttpPut("profile/photo")]
    public Task<ProfileResponse> UpdatePhoto(IdRequest request, CancellationToken ct) =>
        profile.UpdatePhotoAsync(User.GetUserId(), request, ct);

    [Authorize]
    [HttpDelete("profile/photo")]
    public Task<ProfileResponse> RemovePhoto(CancellationToken ct) =>
        profile.RemovePhotoAsync(User.GetUserId(), ct);

    [Authorize]
    [HttpPatch("profile/password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        await profile.ChangePasswordAsync(User.GetUserId(), request, ct);
        return NoContent();
    }

    private SessionResponse StartSession(AuthResponse session)
    {
        refreshCookie.Write(Response, session.RefreshToken);
        return new SessionResponse(session.Token, session.Data);
    }

    private ObjectResult EndSession(AppException error)
    {
        refreshCookie.Delete(Response);
        return StatusCode(error.StatusCode, new ExceptionResponse(error.StatusCode, error.Message, HttpContext.TraceIdentifier));
    }
}
