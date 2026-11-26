using FourLingo.Domain.Users;
using FourLingo.Infrastructure.Identity;
using FourLingo.Infrastructure.Persistence;
using FourLingo.IntegrationTests.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FourLingo.IntegrationTests.Persistence;

public sealed class SeedOnStartupTests
{
    [Fact]
    public async Task SeedersRunWhenMigrationsAreDisabled()
    {
        using var factory = new SeedOnStartupApiFactory(seedOnStartup: true);

        // The deployment applies migrations itself, the host only seeds.
        await factory.MigrateDatabaseAsync();

        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();

        var roleManager = scope.ServiceProvider
            .GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        Assert.True(await roleManager.RoleExistsAsync(Roles.Student));
        Assert.True(await roleManager.RoleExistsAsync(Roles.Admin));

        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.True(await dbContext.Courses.AnyAsync(
            course => course.Id == ContentSeeder.DemoCourseId));
    }

    [Fact]
    public async Task MigrationsAreNotAppliedWhenDisabled()
    {
        using var factory = new SeedOnStartupApiFactory(seedOnStartup: false);

        // No manual migration: if Database:MigrateOnStartup leaked in from
        // appsettings.Development.json, the host would create the schema here.
        using var client = factory.CreateClient();

        Assert.Equal(0, await factory.CountUserTablesAsync());
    }

    [Fact]
    public async Task SeedOnStartupFalseKeepsSeedingOff()
    {
        using var factory = new SeedOnStartupApiFactory(seedOnStartup: false);
        await factory.MigrateDatabaseAsync();

        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();

        var roleManager = scope.ServiceProvider
            .GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        Assert.False(await roleManager.RoleExistsAsync(Roles.Student));

        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await dbContext.Courses.AnyAsync());
    }
}

internal sealed class SeedOnStartupApiFactory(bool seedOnStartup) : ApiFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);

        // Appended last, so it wins over appsettings.Development.json.
        builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:MigrateOnStartup"] = "false",
                ["Database:SeedOnStartup"] = seedOnStartup ? "true" : "false"
            }));
    }

    public async Task MigrateDatabaseAsync()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite($"Data Source={DatabasePath}")
            .Options;

        await using var dbContext = new AppDbContext(options);
        await dbContext.Database.MigrateAsync();
    }

    public async Task<int> CountUserTablesAsync()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite($"Data Source={DatabasePath}")
            .Options;

        await using var dbContext = new AppDbContext(options);
        return await dbContext.Database
            .SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM sqlite_master WHERE type = 'table'")
            .SingleAsync();
    }
}