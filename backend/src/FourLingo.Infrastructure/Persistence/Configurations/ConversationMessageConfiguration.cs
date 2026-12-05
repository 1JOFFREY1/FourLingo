using FourLingo.Application.Ai;
using FourLingo.Domain.Conversations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FourLingo.Infrastructure.Persistence.Configurations;

public sealed class ConversationMessageConfiguration
    : IEntityTypeConfiguration<ConversationMessage>
{
    public void Configure(EntityTypeBuilder<ConversationMessage> builder)
    {
        builder.ToTable("ConversationMessages");
        builder.HasKey(message => message.Id);

        // Stored as the API codes "assistant"/"user" (not enum names), so the
        // quota SQL filters the same values the client sees.
        builder.Property(message => message.Role)
            .HasConversion(
                role => ConversationRoles.ToCode(role),
                code => ConversationRoles.Parse(code))
            .HasMaxLength(16)
            .IsRequired();

        builder.Property(message => message.Text).IsRequired().HasMaxLength(500);
        builder.Property(message => message.CreatedAtUtc).IsRequired();

        // §8 п. 8: sequence is the order inside a session and must be unique.
        builder.HasIndex(message => new { message.ConversationId, message.Sequence })
            .IsUnique();

        builder.HasOne(message => message.Conversation)
            .WithMany(conversation => conversation.Messages)
            .HasForeignKey(message => message.ConversationId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
