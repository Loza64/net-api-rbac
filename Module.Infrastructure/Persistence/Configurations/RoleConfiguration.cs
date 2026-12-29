using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Module.Domain.Entities;

namespace Module.Infrastructure.Persistence.Configurations;

public class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> b)
    {
        b.ToTable("ROLES");
        b.Property(x => x.Name).HasMaxLength(50).IsRequired();
        b.HasIndex(x => new { x.Name, x.DeletedAt }).IsUnique();
        b.HasQueryFilter(x => x.DeletedAt == null);

        b.HasMany(r => r.Permissions).WithMany(p => p.Roles)
            .UsingEntity<Dictionary<string, object>>(
                "ROLE_PERMISSIONS",
                j => j.HasOne<Permission>().WithMany().HasForeignKey("PERMISSION_ID"),
                j => j.HasOne<Role>().WithMany().HasForeignKey("ROLE_ID"),
                j =>
                {
                    j.ToTable("ROLE_PERMISSIONS");
                    j.HasKey("ROLE_ID", "PERMISSION_ID");
                });
    }
}
