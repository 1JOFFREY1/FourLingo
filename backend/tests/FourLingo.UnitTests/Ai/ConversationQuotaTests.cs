using FourLingo.Application.Ai;

namespace FourLingo.UnitTests.Ai;

public sealed class ConversationQuotaTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 27, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1000, 1)]
    [InlineData(1200, 2)]
    [InlineData(43_200_000, 43_200)]
    public void RetryAfterRoundsUpAndNeverDropsBelowOne(
        int milliseconds,
        int expectedSeconds)
    {
        var nextMidnight = Now.AddMilliseconds(milliseconds);

        Assert.Equal(
            expectedSeconds,
            ConversationQuota.RetryAfterSeconds(Now, nextMidnight));
    }
}
