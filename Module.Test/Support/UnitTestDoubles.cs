using Module.Application.Abstractions;
using Module.Application.Common;
using Module.Application.Services;

namespace Module.Test.Support;

public sealed class FakePasswordHasher : IPasswordHasher
{
    public static string HashOf(string password) => $"hashed:{password}";

    public string Hash(string password) => HashOf(password);

    public bool Verify(string password, string hash) => hash == HashOf(password);
}

public sealed class FakePermissionService : IPermissionService
{
    public int InvalidateCount { get; private set; }

    public Task<IReadOnlySet<string>> GetPermissionsAsync(long userId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlySet<string>>(new HashSet<string>());

    public Task<bool> IsActiveAsync(long userId, CancellationToken ct = default) => Task.FromResult(true);

    public void InvalidateAll() => InvalidateCount++;
}

public sealed class StubActorProvider(Actor actor) : IActorProvider
{
    public Task<Actor> GetAsync(long userId, CancellationToken ct) => Task.FromResult(actor);
}

public sealed class FakeCurrentUser(long? userId) : ICurrentUser
{
    public long? UserId { get; set; } = userId;
}
