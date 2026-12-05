using FourLingo.Domain.Content;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FourLingo.Infrastructure.Persistence.Configurations;

public sealed class ExerciseAttemptConfiguration : IEntityTypeConfiguration<ExerciseAttempt>
{
    public void Configure(EntityTypeBuilder<ExerciseAttempt> builder)
    {
        builder.ToTable("ExerciseAttempts");
        builder.HasKey(attempt => attempt.Id);
        builder.Property(attempt => attempt.Order).IsRequired();
        builder.Property(attempt => attempt.AnswerJson).HasColumnType("TEXT");
        builder.Property(attempt => attempt.XpEarned).HasDefaultValue(0).IsRequired();
        builder.HasIndex(attempt => new { attempt.LessonAttemptId, attempt.ExerciseId }).IsUnique();
        builder.HasIndex(attempt => new { attempt.LessonAttemptId, attempt.Order }).IsUnique();

        // §9.4 (#81b): the overview reads the latest answered exercise per user.
        builder.HasIndex(attempt => attempt.AnsweredAtUtc);
        builder.HasOne(attempt => attempt.LessonAttempt)
            .WithMany(lessonAttempt => lessonAttempt.ExerciseAttempts)
            .HasForeignKey(attempt => attempt.LessonAttemptId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(attempt => attempt.Exercise)
            .WithMany()
            .HasForeignKey(attempt => attempt.ExerciseId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
