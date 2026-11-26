using Microsoft.AspNetCore.Identity;

namespace FourLingo.Infrastructure.Identity;

public sealed class AppUser : IdentityUser<Guid>
{
    public string? DisplayName { get; set; }

    public string? TimeZoneId { get; set; }

    public int DailyGoalXp { get; set; } = 50;

    /// <summary>
    /// Goal that will replace <see cref="DailyGoalXp"/> from
    /// <see cref="PendingDailyGoalFromLocalDate"/> (§6: the change applies from
    /// the next local window). Both fields are cleared when it is promoted.
    /// </summary>
    public int? PendingDailyGoalXp { get; set; }

    /// <summary>First local day on which <see cref="PendingDailyGoalXp"/> applies.</summary>
    public DateOnly? PendingDailyGoalFromLocalDate { get; set; }

    public int Level { get; set; } = 1;

    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
