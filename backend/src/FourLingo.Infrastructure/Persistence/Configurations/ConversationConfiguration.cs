using FourLingo.Domain.Conversations;
using FourLingo.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FourLingo.Infrastructure.Persistence.Configurations;

public sealed class ConversationConfiguration : IEntityTypeConfiguration<Conversation>
{
    public void Configure(EntityTypeBuilder<Conversation> builder)
    {
        builder.ToTable("Conversations");
        builder.HasKey(conversation => conversation.Id);
        builder.Property(conversation => conversation.ScenarioCode)
            .IsRequired()
            .HasMaxLength(50);
        builder.Property(conversation => conversation.CreatedAtUtc).IsRequired();

        // "My sessions" and the quota join start from the owner.
        builder.HasIndex(conversation => conversation.UserId);

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(conversation => conversation.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
