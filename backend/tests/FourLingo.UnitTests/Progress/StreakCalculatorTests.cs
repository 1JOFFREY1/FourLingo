using FourLingo.Application.Progress;

namespace FourLingo.UnitTests.Progress;

public sealed class StreakCalculatorTests
{
    private static readonly DateOnly Today = new(2026, 11, 24);

    [Fact]
    public void GoalNotMetKeepsEverythingAsItWas()
    {
        var outcome = StreakCalculator.Transition(
            Today.AddDays(-1),
            Today,
            currentStreak: 5,
            bestStreak: 9,
            freezeCount: 2,
            goalMetToday: false);

        Assert.Equal(5, outcome.CurrentStreak);
        Assert.Equal(9, outcome.BestStreak);
        Assert.Equal(2, outcome.FreezeCount);
        Assert.Equal(Today.AddDays(-1), outcome.LastGoalLocalDate);
    }

    [Fact]
    public void GoalNotMetOnFirstDayKeepsTheStreakEmpty()
    {
        var outcome = StreakCalculator.Transition(
            lastGoalLocalDate: null,
            Today,
            currentStreak: 0,
            bestStreak: 0,
            freezeCount: 0,
            goalMetToday: false);

        Assert.Equal(0, outcome.CurrentStreak);
        Assert.Null(outcome.LastGoalLocalDate);
    }

    [Fact]
    public void SameLocalDayIsCountedOnlyOnce()
    {
        var outcome = StreakCalculator.Transition(
            Today,
            Today,
            currentStreak: 5,
            bestStreak: 5,
            freezeCount: 1,
            goalMetToday: true);

        Assert.Equal(5, outcome.CurrentStreak);
        Assert.Equal(5, outcome.BestStreak);
        Assert.Equal(1, outcome.FreezeCount);
        Assert.Equal(Today, outcome.LastGoalLocalDate);
    }

    [Fact]
    public void ConsecutiveDayGrowsTheStreakAndBest()
    {
        var outcome = StreakCalculator.Transition(
            Today.AddDays(-1),
            Today,
            currentStreak: 6,
            bestStreak: 6,
            freezeCount: 0,
            goalMetToday: true);

        Assert.Equal(7, outcome.CurrentStreak);
        Assert.Equal(7, outcome.BestStreak);
        Assert.Equal(Today, outcome.LastGoalLocalDate);
    }

    [Fact]
    public void ConsecutiveDayNeverLowersTheBestStreak()
    {
        var outcome = StreakCalculator.Transition(
            Today.AddDays(-1),
            Today,
            currentStreak: 2,
            bestStreak: 10,
            freezeCount: 0,
            goalMetToday: true);

        Assert.Equal(3, outcome.CurrentStreak);
        Assert.Equal(10, outcome.BestStreak);
    }

    [Fact]
    public void FirstMetGoalStartsTheStreakAtOne()
    {
        var outcome = StreakCalculator.Transition(
            lastGoalLocalDate: null,
            Today,
            currentStreak: 0,
            bestStreak: 0,
            freezeCount: 0,
            goalMetToday: true);

        Assert.Equal(1, outcome.CurrentStreak);
        Assert.Equal(1, outcome.BestStreak);
        Assert.Equal(Today, outcome.LastGoalLocalDate);
    }

    [Fact]
    public void GapSpendsOneFreezeAndPreservesTheStreak()
    {
        var outcome = StreakCalculator.Transition(
            Today.AddDays(-3),
            Today,
            currentStreak: 7,
            bestStreak: 7,
            freezeCount: 2,
            goalMetToday: true);

        // A frozen day keeps the streak but does not grow it (§5.3).
        Assert.Equal(7, outcome.CurrentStreak);
        Assert.Equal(7, outcome.BestStreak);
        Assert.Equal(1, outcome.FreezeCount);
        Assert.Equal(Today, outcome.LastGoalLocalDate);
    }

    [Fact]
    public void GapWithoutFreezeRestartsTheStreakAtOne()
    {
        var outcome = StreakCalculator.Transition(
            Today.AddDays(-2),
            Today,
            currentStreak: 7,
            bestStreak: 7,
            freezeCount: 0,
            goalMetToday: true);

        Assert.Equal(1, outcome.CurrentStreak);
        Assert.Equal(7, outcome.BestStreak);
        Assert.Equal(0, outcome.FreezeCount);
        Assert.Equal(Today, outcome.LastGoalLocalDate);
    }

    [Fact]
    public void FrozenGapRaisesBestStreakOfARestartedStreak()
    {
        var outcome = StreakCalculator.Transition(
            Today.AddDays(-5),
            Today,
            currentStreak: 3,
            bestStreak: 3,
            freezeCount: 1,
            goalMetToday: true);

        Assert.Equal(3, outcome.CurrentStreak);
        Assert.Equal(3, outcome.BestStreak);
        Assert.Equal(0, outcome.FreezeCount);
    }

    [Fact]
    public void FrozenGapKeepsAtLeastOneDay()
    {
        // Defensive: a stored streak of 0 with a freeze must not become a
        // "preserved" zero-day streak.
        var outcome = StreakCalculator.Transition(
            Today.AddDays(-4),
            Today,
            currentStreak: 0,
            bestStreak: 0,
            freezeCount: 2,
            goalMetToday: true);

        Assert.Equal(1, outcome.CurrentStreak);
        Assert.Equal(1, outcome.BestStreak);
        Assert.Equal(1, outcome.FreezeCount);
    }

    [Fact]
    public void ClockShiftBackwardsLeavesTheStreakAlone()
    {
        // A completion stored with an earlier local date (clock shift, zone
        // edit) must not rewind a counted day.
        var outcome = StreakCalculator.Transition(
            Today,
            Today.AddDays(-2),
            currentStreak: 6,
            bestStreak: 6,
            freezeCount: 2,
            goalMetToday: true);

        Assert.Equal(6, outcome.CurrentStreak);
        Assert.Equal(6, outcome.BestStreak);
        Assert.Equal(2, outcome.FreezeCount);
        Assert.Equal(Today, outcome.LastGoalLocalDate);
    }

    [Fact]
    public void DecayResetsALapsedStreakWithoutAFreeze()
    {
        var outcome = StreakCalculator.DecayIfLapsed(
            Today.AddDays(-5),
            Today,
            currentStreak: 7,
            bestStreak: 12,
            freezeCount: 0);

        // §5.3: a missed day without a freeze ends the series; the best one is
        // history and survives.
        Assert.Equal(0, outcome.CurrentStreak);
        Assert.Equal(12, outcome.BestStreak);
        Assert.Equal(Today.AddDays(-5), outcome.LastGoalLocalDate);
    }

    [Fact]
    public void DecayKeepsYesterdayAndToday()
    {
        foreach (var past in new[] { Today, Today.AddDays(-1) })
        {
            var outcome = StreakCalculator.DecayIfLapsed(
                past,
                Today,
                currentStreak: 7,
                bestStreak: 7,
                freezeCount: 0);

            Assert.Equal(7, outcome.CurrentStreak);
        }
    }

    [Fact]
    public void DecayRespectsAFreeze()
    {
        var outcome = StreakCalculator.DecayIfLapsed(
            Today.AddDays(-5),
            Today,
            currentStreak: 7,
            bestStreak: 7,
            freezeCount: 1);

        // The freeze is not spent on read: it is spent by the next completion.
        Assert.Equal(7, outcome.CurrentStreak);
        Assert.Equal(1, outcome.FreezeCount);
    }

    [Fact]
    public void DecayOfAUserWithoutAStreakIsNeutral()
    {
        var outcome = StreakCalculator.DecayIfLapsed(
            lastGoalLocalDate: null,
            Today,
            currentStreak: 0,
            bestStreak: 0,
            freezeCount: 0);

        Assert.Equal(0, outcome.CurrentStreak);
        Assert.Null(outcome.LastGoalLocalDate);
    }

    [Fact]
    public void FreezesAreNeverEarnedByTheTransition()
    {
        foreach (var gap in new[] { 0, 1, 2, 10, 100 })
        {
            var outcome = StreakCalculator.Transition(
                Today.AddDays(-gap),
                Today,
                currentStreak: 4,
                bestStreak: 4,
                freezeCount: 2,
                goalMetToday: true);

            Assert.True(outcome.FreezeCount <= 2);
        }
    }
}
