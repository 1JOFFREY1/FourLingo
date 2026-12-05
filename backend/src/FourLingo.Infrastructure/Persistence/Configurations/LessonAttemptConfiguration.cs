using FourLingo.Domain.Content;
using FourLingo.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FourLingo.Infrastructure.Persistence.Configurations;

public sealed class LessonAttemptConfiguration : IEntityTypeConfiguration<LessonAttempt>
{
    public void Configure(EntityTypeBuilder<LessonAttempt> builder)
    {
        builder.ToTable("LessonAttempts");
        builder.HasKey(attempt => attempt.Id);
        builder.Property(attempt => attempt.StartedAtUtc).IsRequired();
        builder.Property(attempt => attempt.XpEarned).HasDefaultValue(0).IsRequired();
        builder.HasIndex(attempt => new { attempt.UserId, attempt.LessonId, attempt.CompletedAtUtc });

        // §9.4 (#81b): the overview reads the latest started/completed attempt
        // per user, and the lesson statistics groups completions by lesson.
        builder.HasIndex(attempt => attempt.StartedAtUtc);
        builder.HasIndex(attempt => attempt.CompletedAtUtc);
        builder.HasIndex(attempt => new { attempt.LessonId, attempt.CompletedAtUtc });
        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(attempt => attempt.UserId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(attempt => attempt.Lesson)
            .WithMany(lesson => lesson.Attempts)
            .HasForeignKey(attempt => attempt.LessonId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
