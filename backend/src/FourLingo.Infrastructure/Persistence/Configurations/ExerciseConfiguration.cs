using FourLingo.Domain.Content;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FourLingo.Infrastructure.Persistence.Configurations;

public sealed class ExerciseConfiguration : IEntityTypeConfiguration<Exercise>
{
    public void Configure(EntityTypeBuilder<Exercise> builder)
    {
        builder.ToTable("Exercises");
        builder.HasKey(exercise => exercise.Id);
        builder.Property(exercise => exercise.Type).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(exercise => exercise.Prompt).IsRequired().HasMaxLength(2000);
        builder.Property(exercise => exercise.AnswerKeyJson).HasColumnType("TEXT");
        builder.Property(exercise => exercise.Order).IsRequired();
        builder.HasIndex(exercise => new { exercise.LessonId, exercise.Order }).IsUnique();
        builder.HasOne(exercise => exercise.Lesson)
            .WithMany(lesson => lesson.Exercises)
            .HasForeignKey(exercise => exercise.LessonId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
