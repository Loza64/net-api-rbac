using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Module.Application.Abstractions;
using Module.Domain.Entities;
using Module.Infrastructure.Persistence;

namespace Module.Test.Support;

public sealed class UnitTestDb : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly DbContextOptions<AppDbContext> _options;

    public UnitTestDb()
    {
        _connection.Open();
        _options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .UseUpperSnakeCaseNamingConvention()
            .Options;

        using var db = NewContext();
        db.Database.EnsureCreated();
    }

    public AppDbContext NewContext(ICurrentUser? currentUser = null) => new(_options, currentUser);

    public async Task<Permission[]> AddPermissionsAsync(params string[] names)
    {
        await using var db = NewContext();
        var permissions = names.Select(name => new Permission { Name = name, Title = name }).ToArray();
        db.Permissions.AddRange(permissions);
        await db.SaveChangesAsync();
        return permissions;
    }

    public async Task<Role> AddRoleAsync(string name, int level, params Permission[] permissions)
    {
        await using var db = NewContext();
        var ids = permissions.Select(permission => permission.Id).ToList();
        var role = new Role
        {
            Name = name,
            Level = level,
            Permissions = await db.Permissions.Where(permission => ids.Contains(permission.Id)).ToListAsync()
        };
        db.Roles.Add(role);
        await db.SaveChangesAsync();
        return role;
    }

    public async Task<User> AddUserAsync(string username, Role role, string password = "Secret123", bool blocked = false)
    {
        await using var db = NewContext();
        var user = new User
        {
            Username = username,
            Email = $"{username}@unit.test",
            Password = FakePasswordHasher.HashOf(password),
            Name = username,
            Surname = "Test",
            Blocked = blocked,
            RoleId = role.Id
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    public void Dispose() => _connection.Dispose();
}
