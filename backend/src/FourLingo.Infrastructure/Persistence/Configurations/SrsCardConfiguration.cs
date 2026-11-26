using FourLingo.Domain.Srs;
using FourLingo.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FourLingo.Infrastructure.Persistence.Configurations;

public sealed class SrsCardConfiguration : IEntityTypeConfiguration<SrsCard>
{
    public void Configure(EntityTypeBuilder<SrsCard> builder)
    {
        builder.ToTable("SrsCards");
        builder.HasKey(card => card.Id);

        builder.Property(card => card.TagCode).IsRequired().HasMaxLength(64);
        builder.Property(card => card.TagName).IsRequired().HasMaxLength(120);
        builder.Property(card => card.Prompt).IsRequired().HasMaxLength(2000);
        builder.Property(card => card.Answer).IsRequired().HasMaxLength(2000);
        builder.Property(card => card.Ease).IsRequired();
        builder.Property(card => card.IntervalDays).IsRequired();
        builder.Property(card => card.Repetitions).IsRequired();
        builder.Property(card => card.NextReviewAtUtc).IsRequired();
        builder.Property(card => card.CreatedAtUtc).IsRequired();

        // §4.1: one card per exercise per learner. This is what makes a repeated
        // lesson completion a no-op instead of a duplicate (and never resets the
        // existing schedule).
        builder.HasIndex(card => new { card.UserId, card.SourceExerciseId })
            .IsUnique();

        // §4.4: the due queue filters and sorts on this pair.
        builder.HasIndex(card => new { card.UserId, card.NextReviewAtUtc });

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(card => card.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}