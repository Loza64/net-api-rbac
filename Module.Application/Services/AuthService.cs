using Microsoft.EntityFrameworkCore;
using Module.Application.Abstractions;
using Module.Application.Common;
using Module.Application.Contracts.Auth;
using Module.Application.Mappings;
using Module.Domain.Constants;
using Module.Domain.Entities;
using System.Collections.Concurrent;

namespace Module.Application.Services;

public class AuthService(IApplicationDbContext db, IUnitOfWork unitOfWork, IPasswordHasher hasher, ITokenService tokens) : IAuthService
{
    private const int MaxFailedLogins = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    private static readonly ConcurrentDictionary<Type, string> DummyHashes = new();

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        var user = await FindByUsernameOrEmailAsync(request.Username.TrimLower(), ct);
        var validPassword = hasher.Verify(request.Password, user?.Password ?? DummyHash());
        if (user is null)
            throw AppException.Unauthorized();

        var now = DateTime.UtcNow;
        if (user.LockoutUntil > now)
            throw AppException.Unauthorized();

        if (!validPassword)
        {
            await RegisterFailedLoginAsync(user, now, ct);
            throw AppException.Unauthorized();
        }

        EnsureCanAuthenticate(user);
        await ResetFailedLoginsAsync(user, ct);
        return await IssueAsync(user, Guid.NewGuid(), ct);
    }

    private Task<User?> FindByUsernameOrEmailAsync(string login, CancellationToken ct) =>
        db.Users
            .Include(u => u.Role).ThenInclude(r => r.Permissions)
            .Include(u => u.Photo)
            .FirstOrDefaultAsync(u => u.Username == login || u.Email == login, ct);

    private string DummyHash() =>
        DummyHashes.GetOrAdd(hasher.GetType(), _ => hasher.Hash(Guid.NewGuid().ToString("N")));

    private Task<int> RegisterFailedLoginAsync(User user, DateTime now, CancellationToken ct)
    {
        var failures = user.FailedLoginCount + 1;
        var locked = failures >= MaxFailedLogins;
        var newCount = locked ? 0 : failures;
        DateTime? lockoutUntil = locked ? now.Add(LockoutDuration) : null;

        return db.Users
            .Where(u => u.Id == user.Id)
            .ExecuteUpdateAsync(s => s
                .SetProperty(u => u.FailedLoginCount, newCount)
                .SetProperty(u => u.LockoutUntil, lockoutUntil), ct);
    }

    private async Task ResetFailedLoginsAsync(User user, CancellationToken ct)
    {
        if (user.FailedLoginCount == 0 && user.LockoutUntil is null) return;

        await db.Users
            .Where(u => u.Id == user.Id)
            .ExecuteUpdateAsync(s => s
                .SetProperty(u => u.FailedLoginCount, 0)
                .SetProperty(u => u.LockoutUntil, (DateTime?)null), ct);
    }

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken ct)
    {
        var username = request.Username.TrimLower();
        var email = request.Email.TrimLower();

        await db.Users.EnsureUsernameAndEmailAvailableAsync(username, email, exceptUserId: null, ct);

        var role = await db.Roles.Include(r => r.Permissions)
                       .FirstOrDefaultAsync(r => r.Name == RoleNames.User && r.Active, ct)
                   ?? throw AppException.Conflict("El registro no está disponible: falta el rol por defecto.");

        var user = new User
        {
            Username = username,
            Email = email,
            Password = hasher.Hash(request.Password),
            Name = request.Name.Trim(),
            Surname = request.Surname.Trim(),
            RoleId = role.Id,
            Role = role
        };
        return await unitOfWork.ExecuteInTransactionAsync(async transactionCt =>
        {
            db.Users.Add(user);
            await unitOfWork.SaveChangesAsync(transactionCt);

            return await IssueAsync(user, Guid.NewGuid(), transactionCt);
        }, ct);
    }

    public async Task<AuthResponse> RefreshAsync(RefreshRequest request, CancellationToken ct)
    {
        var stored = await FindRefreshTokenAsync(request.RefreshToken, ct);
        if (stored?.User is null)
            throw InvalidRefreshToken();

        if (stored.Used || stored.Revoked)
        {
            await RevokeFamilyAsync(stored.FamilyId, ct);
            throw InvalidRefreshToken();
        }

        if (stored.ExpiresAt <= DateTime.UtcNow)
            throw AppException.Unauthorized("Refresh token expirado.");

        EnsureCanAuthenticate(stored.User);
        return await RotateAsync(stored, ct) ?? throw InvalidRefreshToken();
    }

    private Task<RefreshToken?> FindRefreshTokenAsync(string rawToken, CancellationToken ct)
    {
        var hash = tokens.HashRefreshToken(rawToken);
        return db.RefreshTokens
            .Include(t => t.User).ThenInclude(u => u.Role).ThenInclude(r => r.Permissions)
            .Include(t => t.User).ThenInclude(u => u.Photo)
            .FirstOrDefaultAsync(t => t.Token == hash, ct);
    }

    private Task<AuthResponse?> RotateAsync(RefreshToken stored, CancellationToken ct) =>
        unitOfWork.ExecuteInTransactionAsync<AuthResponse?>(async transactionCt =>
        {
            var marked = await db.RefreshTokens
                .Where(t => t.Id == stored.Id && !t.Used)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.Used, true), transactionCt);

            if (marked == 0)
            {
                await RevokeFamilyAsync(stored.FamilyId, transactionCt);
                return null;
            }

            return await IssueAsync(stored.User, stored.FamilyId, transactionCt);
        }, ct);

    public async Task LogoutAsync(LogoutRequest request, CancellationToken ct)
    {
        var hash = tokens.HashRefreshToken(request.RefreshToken);
        var familyId = await db.RefreshTokens
            .Where(t => t.Token == hash)
            .Select(t => (Guid?)t.FamilyId)
            .FirstOrDefaultAsync(ct);

        if (familyId is not null)
            await RevokeFamilyAsync(familyId.Value, ct);
    }

    private static void EnsureCanAuthenticate(User user)
    {
        if (user.Blocked) throw AppException.Forbidden("Usuario bloqueado.");
        if (!user.Role.Active) throw AppException.Forbidden("El rol del usuario está inactivo.");
    }

    private Task<int> RevokeFamilyAsync(Guid familyId, CancellationToken ct) =>
        db.RefreshTokens.Where(t => t.FamilyId == familyId).RevokeAsync(ct);

    private async Task<AuthResponse> IssueAsync(User user, Guid familyId, CancellationToken ct)
    {
        var refresh = tokens.CreateRefreshToken();
        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            Token = refresh.Hash,
            FamilyId = familyId,
            ExpiresAt = refresh.ExpiresAt
        });
        await unitOfWork.SaveChangesAsync(ct);

        return new AuthResponse(tokens.CreateAccessToken(user), refresh.Raw, user.ToProfileResponse());
    }

    private static AppException InvalidRefreshToken() => AppException.Unauthorized("Refresh token inválido.");
}
