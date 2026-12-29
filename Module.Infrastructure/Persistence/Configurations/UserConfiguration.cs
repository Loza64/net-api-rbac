using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Module.Domain.Entities;

namespace Module.Infrastructure.Persistence.Configurations;

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> b)
    {
        b.ToTable("USERS");
        b.Property(x => x.Username).HasMaxLength(50).IsRequired();
        b.Property(x => x.Email).HasMaxLength(255).IsRequired();
        b.Property(x => x.Password).HasMaxLength(100).IsRequired();
        b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        b.Property(x => x.Surname).HasMaxLength(100).IsRequired();

        b.HasIndex(x => new { x.Email, x.DeletedAt }).IsUnique();
        b.HasIndex(x => new { x.Username, x.DeletedAt }).IsUnique();

        b.HasOne(x => x.Role).WithMany(r => r.Users)
            .HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Photo).WithMany()
            .HasForeignKey(x => x.PhotoId).OnDelete(DeleteBehavior.SetNull);

        b.HasQueryFilter(x => x.DeletedAt == null);
    }
}
