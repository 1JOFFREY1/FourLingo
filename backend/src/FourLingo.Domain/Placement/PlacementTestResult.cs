namespace FourLingo.Domain.Placement;

/// <summary>
/// One recorded placement-test pass (§3.3). The row is history for analytics
/// and does not influence the profile by itself; the applied level is copied
/// into <c>AppUser.Level</c> when it raises it.
/// </summary>
public sealed class PlacementTestResult
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public DateTimeOffset TakenAtUtc { get; set; }

    public int CorrectCount { get; set; }

    public int QuestionCount { get; set; }

    public int ComputedLevel { get; set; }

    public int AppliedLevel { get; set; }
}