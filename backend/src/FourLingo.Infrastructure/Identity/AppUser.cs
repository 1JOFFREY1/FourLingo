using Microsoft.AspNetCore.Identity;

namespace FourLingo.Infrastructure.Identity;

public sealed class AppUser : IdentityUser<Guid>
{
    public string? DisplayName { get; set; }

    public string? TimeZoneId { get; set; }

    public int DailyGoalXp { get; set; } = 50;

    public int Level { get; set; } = 1;

    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
