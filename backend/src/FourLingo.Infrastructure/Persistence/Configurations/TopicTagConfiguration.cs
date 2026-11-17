using FourLingo.Domain.Content;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FourLingo.Infrastructure.Persistence.Configurations;

public sealed class TopicTagConfiguration : IEntityTypeConfiguration<TopicTag>
{
    public void Configure(EntityTypeBuilder<TopicTag> builder)
    {
        builder.ToTable("TopicTags");
        builder.HasKey(tag => tag.Id);
        builder.Property(tag => tag.Code).IsRequired().HasMaxLength(64);
        builder.Property(tag => tag.Name).IsRequired().HasMaxLength(120);
        builder.HasIndex(tag => tag.Code).IsUnique();
    }
}
