using FourLingo.Domain.Progress;
using FourLingo.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FourLingo.Infrastructure.Persistence.Configurations;

public sealed class XpEventConfiguration : IEntityTypeConfiguration<XpEvent>
{
    public void Configure(EntityTypeBuilder<XpEvent> builder)
    {
        builder.ToTable("XpEvents");
        builder.HasKey(xpEvent => xpEvent.Id);
        builder.Property(xpEvent => xpEvent.Source).IsRequired().HasMaxLength(50);
        builder.Property(xpEvent => xpEvent.Amount).IsRequired();
        builder.Property(xpEvent => xpEvent.CreatedAtUtc).IsRequired();

        // One accrual per source object: this is what makes XP idempotent
        // even if two requests somehow reach the write path.
        builder.HasIndex(xpEvent => new { xpEvent.UserId, xpEvent.Source, xpEvent.SourceId })
            .IsUnique();

        // "XP for today" and similar per-day reads.
        builder.HasIndex(xpEvent => new { xpEvent.UserId, xpEvent.CreatedAtUtc });

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(xpEvent => xpEvent.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
