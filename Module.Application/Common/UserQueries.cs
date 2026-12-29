using Microsoft.EntityFrameworkCore;
using Module.Domain.Entities;

namespace Module.Application.Common;

public static class UserQueries
{
    public static async Task EnsureUsernameAndEmailAvailableAsync(
        this IQueryable<User> users, string username, string email, long? exceptUserId, CancellationToken ct)
    {
        var others = exceptUserId is { } id ? users.Where(u => u.Id != id) : users;

        if (await others.AnyAsync(u => u.Email == email, ct))
            throw AppException.Conflict("El email ya está en uso.");
        if (await others.AnyAsync(u => u.Username == username, ct))
            throw AppException.Conflict("El nombre de usuario ya está en uso.");
    }
}
