using FourLingo.Domain.Progress;
using FourLingo.Infrastructure.Identity;
using FourLingo.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FourLingo.IntegrationTests.Progress;

public sealed class ProgressSchemaTests
{
    [Fact]
    public async Task MigrationCreatesProgressTables()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var dbContext = CreateContext(connection);

        await dbContext.Database.MigrateAsync();

        Assert.Contains(
            await dbContext.Database.GetAppliedMigrationsAsync(),
            migration => migration.EndsWith("_AddProgressGamification", StringComparison.Ordinal));

        foreach (var table in new[] { "XpEvents", "UserAchievements", "Streaks" })
        {
            var count = await dbContext.Database
                .SqlQueryRaw<int>(
                    "SELECT COUNT(*) AS Value FROM sqlite_master WHERE type = 'table' AND name = {0}",
                    table)
                .SingleAsync();

            Assert.Equal(1, count);
        }
    }

    [Fact]
    public async Task DuplicateXpEventIsRejected()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var dbContext = CreateContext(connection);
        await dbContext.Database.MigrateAsync();

        var userId = await AddUserAsync(dbContext);
        var sourceId = Guid.NewGuid();

        dbContext.XpEvents.AddRange(
            CreateXpEvent(userId, sourceId),
            CreateXpEvent(userId, sourceId));

        await Assert.ThrowsAsync<DbUpdateException>(() => dbContext.SaveChangesAsync());
    }

    [Fact]
    public async Task DuplicateAchievementCodeIsRejected()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var dbContext = CreateContext(connection);
        await dbContext.Database.MigrateAsync();

        var userId = await AddUserAsync(dbContext);

        dbContext.UserAchievements.AddRange(
            new UserAchievement
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                Code = "first_lesson",
                EarnedAtUtc = DateTimeOffset.UtcNow
            },
            new UserAchievement
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                Code = "first_lesson",
                EarnedAtUtc = DateTimeOffset.UtcNow
            });

        await Assert.ThrowsAsync<DbUpdateException>(() => dbContext.SaveChangesAsync());
    }

    [Fact]
    public async Task NewUserGetsDefaultDailyGoalOfFifty()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var dbContext = CreateContext(connection);
        await dbContext.Database.MigrateAsync();

        var userId = await AddUserAsync(dbContext);

        dbContext.ChangeTracker.Clear();
        var stored = await dbContext.Users.SingleAsync(user => user.Id == userId);

        Assert.Equal(50, stored.DailyGoalXp);
    }

    private static AppDbContext CreateContext(SqliteConnection connection) =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options);

    private static async Task<Guid> AddUserAsync(AppDbContext dbContext)
    {
        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            UserName = $"schema-{Guid.NewGuid():N}@example.com",
            Email = $"schema-{Guid.NewGuid():N}@example.com"
        };

        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync();

        return user.Id;
    }

    private static XpEvent CreateXpEvent(Guid userId, Guid sourceId) => new()
    {
        Id = Guid.NewGuid(),
        UserId = userId,
        Source = XpEvent.LessonAttemptSource,
        SourceId = sourceId,
        Amount = 60,
        CreatedAtUtc = DateTimeOffset.UtcNow
    };
}
