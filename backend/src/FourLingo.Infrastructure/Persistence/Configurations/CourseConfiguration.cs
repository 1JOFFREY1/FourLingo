using FourLingo.Domain.Content;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FourLingo.Infrastructure.Persistence.Configurations;

public sealed class CourseConfiguration : IEntityTypeConfiguration<Course>
{
    public void Configure(EntityTypeBuilder<Course> builder)
    {
        builder.ToTable("Courses");
        builder.HasKey(course => course.Id);
        builder.Property(course => course.Title).IsRequired().HasMaxLength(160);
        builder.Property(course => course.Description).IsRequired().HasMaxLength(2000);
        builder.Property(course => course.Level).IsRequired();
        builder.Property(course => course.IsPublished).IsRequired();
        builder.HasIndex(course => course.IsPublished);
    }
}
