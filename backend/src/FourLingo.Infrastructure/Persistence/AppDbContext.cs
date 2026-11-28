using FourLingo.Domain.Content;
using FourLingo.Domain.Conversations;
using FourLingo.Domain.Placement;
using FourLingo.Domain.Progress;
using FourLingo.Domain.Srs;
using FourLingo.Domain.Users;
using FourLingo.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace FourLingo.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<Course> Courses => Set<Course>();

    public DbSet<Module> Modules => Set<Module>();

    public DbSet<Lesson> Lessons => Set<Lesson>();

    public DbSet<Exercise> Exercises => Set<Exercise>();

    public DbSet<ExerciseOption> ExerciseOptions => Set<ExerciseOption>();

    public DbSet<TopicTag> TopicTags => Set<TopicTag>();

    public DbSet<ExerciseTag> ExerciseTags => Set<ExerciseTag>();

    public DbSet<LessonAttempt> LessonAttempts => Set<LessonAttempt>();

    public DbSet<ExerciseAttempt> ExerciseAttempts => Set<ExerciseAttempt>();

    public DbSet<XpEvent> XpEvents => Set<XpEvent>();

    public DbSet<UserAchievement> UserAchievements => Set<UserAchievement>();

    public DbSet<Streak> Streaks => Set<Streak>();

    public DbSet<PlacementTestResult> PlacementTestResults => Set<PlacementTestResult>();

    public DbSet<SrsCard> SrsCards => Set<SrsCard>();

    public DbSet<Conversation> Conversations => Set<Conversation>();

    public DbSet<ConversationMessage> ConversationMessages => Set<ConversationMessage>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        builder.Entity<AppUser>(user =>
        {
            user.Property(item => item.Level).HasDefaultValue(1);

            // §15 (#81a): the admin user list orders by createdAtUtc descending.
            user.HasIndex(item => item.CreatedAtUtc);
        });

        builder.Entity<RefreshToken>(token =>
        {
            token.ToTable("RefreshTokens");
            token.HasKey(item => item.Id);
            token.Property(item => item.TokenHash)
                .IsRequired()
                .HasMaxLength(64);
            token.Property(item => item.ReplacedByTokenHash)
                .HasMaxLength(64);
            token.HasIndex(item => item.TokenHash).IsUnique();
            token.HasIndex(item => item.UserId);
        });
    }
}
