using FourLingo.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FourLingo.IntegrationTests.Persistence;

public sealed class ContentPersistenceTests
{
    [Fact]
    public async Task MigrationsAndContentSeedAreSafeToRunMoreThanOnce()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var dbContext = new AppDbContext(options);
        await dbContext.Database.MigrateAsync("20261113214900_AddUserLevel");
        Assert.DoesNotContain(
            await dbContext.Database.GetAppliedMigrationsAsync(),
            migration => migration.EndsWith("_AddContentModel", StringComparison.Ordinal));

        await dbContext.Database.MigrateAsync();

        await ContentSeeder.SeedAsync(dbContext);
        await ContentSeeder.SeedAsync(dbContext);

        Assert.Equal(1, await dbContext.Courses.CountAsync());
        Assert.True((await dbContext.Courses.SingleAsync()).IsPublished);
        Assert.Equal(3, await dbContext.Modules.CountAsync());
        Assert.Equal(5, await dbContext.Lessons.CountAsync());
        Assert.Equal(21, await dbContext.Exercises.CountAsync());
        Assert.Empty(await dbContext.ExerciseAttempts.ToListAsync());
        Assert.Equal(21, await dbContext.ExerciseTags.CountAsync());
        Assert.Equal(5, await dbContext.Exercises
            .Select(exercise => exercise.Type)
            .Distinct()
            .CountAsync());
        Assert.Equal(5, await dbContext.ExerciseOptions.CountAsync(option => option.IsCorrect));
        Assert.Contains(
            await dbContext.Database.GetAppliedMigrationsAsync(),
            migration => migration.EndsWith("_AddContentModel", StringComparison.Ordinal));
    }
}
