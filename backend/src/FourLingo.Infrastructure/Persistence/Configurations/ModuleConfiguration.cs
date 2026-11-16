using FourLingo.Domain.Content;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FourLingo.Infrastructure.Persistence.Configurations;

public sealed class ModuleConfiguration : IEntityTypeConfiguration<Module>
{
    public void Configure(EntityTypeBuilder<Module> builder)
    {
        builder.ToTable("Modules");
        builder.HasKey(module => module.Id);
        builder.Property(module => module.Title).IsRequired().HasMaxLength(160);
        builder.Property(module => module.Description).IsRequired().HasMaxLength(1000);
        builder.Property(module => module.Order).IsRequired();
        builder.HasIndex(module => new { module.CourseId, module.Order }).IsUnique();
        builder.HasOne(module => module.Course)
            .WithMany(course => course.Modules)
            .HasForeignKey(module => module.CourseId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
