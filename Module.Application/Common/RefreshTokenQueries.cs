using Microsoft.EntityFrameworkCore;
using Module.Domain.Entities;

namespace Module.Application.Common;

public static class RefreshTokenQueries
{
    public static Task<int> RevokeAsync(this IQueryable<RefreshToken> tokens, CancellationToken ct) =>
        tokens
            .Where(t => !t.Revoked)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.Revoked, true), ct);
}
