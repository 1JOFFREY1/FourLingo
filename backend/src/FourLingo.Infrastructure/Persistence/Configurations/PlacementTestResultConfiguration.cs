using FourLingo.Domain.Placement;
using FourLingo.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FourLingo.Infrastructure.Persistence.Configurations;

public sealed class PlacementTestResultConfiguration
    : IEntityTypeConfiguration<PlacementTestResult>
{
    public void Configure(EntityTypeBuilder<PlacementTestResult> builder)
    {
        builder.ToTable("PlacementTestResults");
        builder.HasKey(result => result.Id);
        builder.Property(result => result.TakenAtUtc).IsRequired();
        builder.Property(result => result.CorrectCount).IsRequired();
        builder.Property(result => result.QuestionCount).IsRequired();
        builder.Property(result => result.ComputedLevel).IsRequired();
        builder.Property(result => result.AppliedLevel).IsRequired();

        // History is read per learner and per period for analytics.
        builder.HasIndex(result => result.UserId);
        builder.HasIndex(result => result.TakenAtUtc);

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(result => result.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}