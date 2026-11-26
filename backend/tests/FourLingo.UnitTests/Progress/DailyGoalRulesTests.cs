using FourLingo.Application.Progress;

namespace FourLingo.UnitTests.Progress;

public sealed class DailyGoalRulesTests
{
    private static readonly DateOnly Today = new(2026, 11, 24);

    [Theory]
    [InlineData(10, true)]
    [InlineData(500, true)]
    [InlineData(100, true)]
    [InlineData(75, true)]
    [InlineData(9, false)]
    [InlineData(501, false)]
    [InlineData(0, false)]
    [InlineData(-10, false)]
    public void TargetRangeIsTenToFiveHundred(int targetXp, bool expected)
    {
        Assert.Equal(expected, DailyGoalRules.IsValidTarget(targetXp));
    }

    [Fact]
    public void NoPendingGoalKeepsTheCurrentOne()
    {
        var result = PendingDailyGoal.Apply(
            currentTargetXp: 50,
            pendingTargetXp: null,
            pendingFromLocalDate: null,
            Today);

        Assert.False(result.Applied);
        Assert.Equal(50, result.EffectiveTargetXp);
    }

    [Fact]
    public void PendingGoalAppliesOnlyFromItsOwnLocalDay()
    {
        var beforeItsDay = PendingDailyGoal.Apply(50, 100, Today.AddDays(1), Today);
        Assert.False(beforeItsDay.Applied);
        Assert.Equal(50, beforeItsDay.EffectiveTargetXp);

        var onItsDay = PendingDailyGoal.Apply(50, 100, Today.AddDays(1), Today.AddDays(1));
        Assert.True(onItsDay.Applied);
        Assert.Equal(100, onItsDay.EffectiveTargetXp);

        // A later day still sees the pending value applied.
        var later = PendingDailyGoal.Apply(50, 100, Today.AddDays(1), Today.AddDays(5));
        Assert.Equal(100, later.EffectiveTargetXp);
    }

    [Fact]
    public void NextLocalDateIsTomorrow()
    {
        Assert.Equal(Today.AddDays(1), DailyGoalRules.NextLocalDate(Today));
    }

    [Fact]
    public void ApplyBeforeItsDayChangesNothing()
    {
        var result = PendingDailyGoal.Apply(50, 100, Today.AddDays(1), Today);

        Assert.False(result.Applied);
        Assert.Equal(50, result.EffectiveTargetXp);
        Assert.Equal(100, result.PendingTargetXp);
        Assert.Equal(Today.AddDays(1), result.PendingFromLocalDate);
    }

    [Fact]
    public void ApplyOnItsDayPromotesAndClearsThePendingFields()
    {
        var result = PendingDailyGoal.Apply(50, 100, Today, Today);

        Assert.True(result.Applied);
        Assert.Equal(100, result.EffectiveTargetXp);
        Assert.Null(result.PendingTargetXp);
        Assert.Null(result.PendingFromLocalDate);
    }

    [Fact]
    public void ApplyIsIdempotentForTheSameDay()
    {
        var first = PendingDailyGoal.Apply(50, 100, Today, Today);
        var second = PendingDailyGoal.Apply(
            first.EffectiveTargetXp,
            first.PendingTargetXp,
            first.PendingFromLocalDate,
            Today);

        Assert.Equal(100, second.EffectiveTargetXp);
        Assert.False(second.Applied);
    }

    [Fact]
    public void CorruptPendingValueIsDiscardedInsteadOfPromoted()
    {
        var result = PendingDailyGoal.Apply(50, 9999, Today, Today);

        Assert.True(result.Applied);
        Assert.Equal(50, result.EffectiveTargetXp);
        Assert.Null(result.PendingTargetXp);
    }
}
