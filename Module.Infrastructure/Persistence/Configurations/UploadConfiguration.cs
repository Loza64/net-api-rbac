using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Module.Domain.Entities;

namespace Module.Infrastructure.Persistence.Configurations;

public class UploadConfiguration : IEntityTypeConfiguration<Upload>
{
    public void Configure(EntityTypeBuilder<Upload> b)
    {
        b.ToTable("UPLOADS");
        b.Property(x => x.PublicId).HasMaxLength(255).IsRequired();
        b.Property(x => x.Url).HasMaxLength(1000).IsRequired();
        b.Property(x => x.SecureUrl).HasMaxLength(1000).IsRequired();
        b.Property(x => x.ResourceType).HasMaxLength(20).IsRequired();
        b.Property(x => x.Format).HasMaxLength(20);
        b.Property(x => x.OriginalFilename).HasMaxLength(255);
        b.Property(x => x.Phash).HasMaxLength(64);
        b.Property(x => x.Blurhash).HasMaxLength(64);
        b.HasIndex(x => x.PublicId).IsUnique();
        b.HasIndex(x => x.CreatedAt);
        b.HasOne(x => x.UploadedBy).WithMany()
            .HasForeignKey(x => x.UploadedById).OnDelete(DeleteBehavior.SetNull);
    }
}
