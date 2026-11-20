using FourLingo.Domain.Content;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FourLingo.Infrastructure.Persistence.Configurations;

public sealed class ExerciseTagConfiguration : IEntityTypeConfiguration<ExerciseTag>
{
    public void Configure(EntityTypeBuilder<ExerciseTag> builder)
    {
        builder.ToTable("ExerciseTags");
        builder.HasKey(tag => new { tag.ExerciseId, tag.TopicTagId });
        builder.HasOne(tag => tag.Exercise)
            .WithMany(exercise => exercise.Tags)
            .HasForeignKey(tag => tag.ExerciseId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(tag => tag.TopicTag)
            .WithMany(tag => tag.Exercises)
            .HasForeignKey(tag => tag.TopicTagId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
