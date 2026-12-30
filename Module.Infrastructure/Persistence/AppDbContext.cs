using Microsoft.EntityFrameworkCore;
using Module.Application.Abstractions;
using Module.Domain.Common;
using Module.Domain.Entities;

namespace Module.Infrastructure.Persistence;

public class AppDbContext(DbContextOptions<AppDbContext> options, ICurrentUser? currentUser = null)
    : DbContext(options), IApplicationDbContext, IUnitOfWork
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Upload> Uploads => Set<Upload>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        ConfigureAuditForeignKeys(modelBuilder);
    }

    public override Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        StampAudit();
        return base.SaveChangesAsync(ct);
    }

    private static void ConfigureAuditForeignKeys(ModelBuilder modelBuilder)
    {
        var audited = modelBuilder.Model.GetEntityTypes()
            .Where(type => typeof(BaseEntity).IsAssignableFrom(type.ClrType))
            .Select(type => type.ClrType)
            .ToList();

        foreach (var type in audited)
        {
            var entity = modelBuilder.Entity(type);
            foreach (var column in new[] { nameof(BaseEntity.CreatedById), nameof(BaseEntity.UpdatedById), nameof(BaseEntity.DeletedById) })
                entity.HasOne(typeof(User)).WithMany().HasForeignKey(column).OnDelete(DeleteBehavior.Restrict);
        }
    }

    private void StampAudit()
    {
        var userId = currentUser?.UserId;
        var now = DateTime.UtcNow;

        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedById ??= userId;
                entry.Entity.UpdatedById = entry.Entity.CreatedById;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = now;
                entry.Entity.UpdatedById = userId;
                if (entry.Property(e => e.DeletedAt).IsModified)
                    entry.Entity.DeletedById = entry.Entity.DeletedAt is null ? null : userId;
            }
        }
    }

    public Task ExecuteInTransactionAsync(Func<CancellationToken, Task> operation, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(operation);

        return ExecuteInTransactionAsync(async token =>
        {
            await operation(token);
            return true;
        }, ct);
    }

    public async Task<TResult> ExecuteInTransactionAsync<TResult>(
        Func<CancellationToken, Task<TResult>> operation,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(operation);

        if (Database.CurrentTransaction is not null)
            throw new InvalidOperationException("A transaction is already active for this unit of work.");

        var strategy = Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await Database.BeginTransactionAsync(ct);
            var result = await operation(ct);
            await SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return result;
        });
    }
}
