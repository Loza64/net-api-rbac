using Module.Application.Common;

namespace Module.Application.Services;

public interface IActorProvider
{
    Task<Actor> GetAsync(long userId, CancellationToken ct);
}
