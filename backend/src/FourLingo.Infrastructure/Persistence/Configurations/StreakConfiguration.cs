using FourLingo.Domain.Progress;
using FourLingo.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FourLingo.Infrastructure.Persistence.Configurations;

public sealed class StreakConfiguration : IEntityTypeConfiguration<Streak>
{
    public void Configure(EntityTypeBuilder<Streak> builder)
    {
        builder.ToTable("Streaks");
        builder.HasKey(streak => streak.UserId);
        builder.Property(streak => streak.CurrentStreak).HasDefaultValue(0).IsRequired();
        builder.Property(streak => streak.BestStreak).HasDefaultValue(0).IsRequired();
        builder.Property(streak => streak.FreezeCount).HasDefaultValue(0).IsRequired();

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(streak => streak.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
