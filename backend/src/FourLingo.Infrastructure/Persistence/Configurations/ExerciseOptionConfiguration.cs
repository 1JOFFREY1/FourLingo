using FourLingo.Domain.Content;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FourLingo.Infrastructure.Persistence.Configurations;

public sealed class ExerciseOptionConfiguration : IEntityTypeConfiguration<ExerciseOption>
{
    public void Configure(EntityTypeBuilder<ExerciseOption> builder)
    {
        builder.ToTable("ExerciseOptions");
        builder.HasKey(option => option.Id);
        builder.Property(option => option.Text).IsRequired().HasMaxLength(500);
        builder.Property(option => option.Order).IsRequired();
        builder.Property(option => option.IsCorrect).IsRequired();
        builder.HasIndex(option => new { option.ExerciseId, option.Order }).IsUnique();
        builder.HasOne(option => option.Exercise)
            .WithMany(exercise => exercise.Options)
            .HasForeignKey(option => option.ExerciseId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
