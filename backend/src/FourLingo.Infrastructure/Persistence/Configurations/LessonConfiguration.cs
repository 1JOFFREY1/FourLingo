using FourLingo.Domain.Content;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FourLingo.Infrastructure.Persistence.Configurations;

public sealed class LessonConfiguration : IEntityTypeConfiguration<Lesson>
{
    public void Configure(EntityTypeBuilder<Lesson> builder)
    {
        builder.ToTable("Lessons");
        builder.HasKey(lesson => lesson.Id);
        builder.Property(lesson => lesson.Title).IsRequired().HasMaxLength(160);
        builder.Property(lesson => lesson.Theory).IsRequired().HasMaxLength(10000);
        builder.Property(lesson => lesson.Order).IsRequired();
        builder.HasIndex(lesson => new { lesson.ModuleId, lesson.Order }).IsUnique();
        builder.HasOne(lesson => lesson.Module)
            .WithMany(module => module.Lessons)
            .HasForeignKey(lesson => lesson.ModuleId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
