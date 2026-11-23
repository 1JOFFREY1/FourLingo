namespace FourLingo.Domain.Progress;

public sealed class UserAchievement
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    /// <summary>
    /// Achievement code from the static catalogue in the application layer.
    /// The catalogue itself is not stored in the database (MVP).
    /// </summary>
    public string Code { get; set; } = string.Empty;

    public DateTimeOffset EarnedAtUtc { get; set; }
}
