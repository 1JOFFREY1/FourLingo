using FourLingo.Domain.Progress;
using FourLingo.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FourLingo.Infrastructure.Persistence.Configurations;

public sealed class UserAchievementConfiguration : IEntityTypeConfiguration<UserAchievement>
{
    public void Configure(EntityTypeBuilder<UserAchievement> builder)
    {
        builder.ToTable("UserAchievements");
        builder.HasKey(achievement => achievement.Id);
        builder.Property(achievement => achievement.Code).IsRequired().HasMaxLength(50);
        builder.Property(achievement => achievement.EarnedAtUtc).IsRequired();

        // An achievement is granted at most once per user.
        builder.HasIndex(achievement => new { achievement.UserId, achievement.Code })
            .IsUnique();

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(achievement => achievement.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
