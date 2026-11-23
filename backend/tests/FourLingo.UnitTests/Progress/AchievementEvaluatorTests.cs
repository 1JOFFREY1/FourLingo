using FourLingo.Application.Progress;

namespace FourLingo.UnitTests.Progress;

public sealed class AchievementEvaluatorTests
{
    private static readonly AchievementEvaluator.AchievementSnapshot Empty = new(
        HasAnyPassedLesson: false,
        HasPerfectLesson: false,
        DistinctPassedLessonsCount: 0,
        CorrectAnswersCount: 0,
        CurrentStreak: 0,
        TotalXp: 0);

    [Fact]
    public void EmptySnapshotEarnsNothing()
    {
        Assert.Empty(AchievementEvaluator.Earned([], Empty));
    }

    [Fact]
    public void CatalogueHasExactlyTheEightContractCodes()
    {
        var expected = new[]
        {
            "first_lesson",
            "perfect_lesson",
            "lessons_10",
            "correct_50",
            "streak_7",
            "streak_30",
            "xp_500",
            "xp_2000"
        };

        Assert.Equal(expected, AchievementCatalog.All.Select(item => item.Code));
    }

    [Fact]
    public void SingleLessonEarnsFirstAndPerfect()
    {
        var snapshot = Empty with
        {
            HasAnyPassedLesson = true,
            HasPerfectLesson = true,
            DistinctPassedLessonsCount = 1
        };

        Assert.Equal(
            ["first_lesson", "perfect_lesson"],
            AchievementEvaluator.Earned([], snapshot));
    }

    [Fact]
    public void FailedLessonWithoutPerfectScoreEarnsNothing()
    {
        var snapshot = Empty with { DistinctPassedLessonsCount = 0 };

        Assert.Empty(AchievementEvaluator.Earned([], snapshot));
    }

    [Theory]
    [InlineData(9, false)]
    [InlineData(10, true)]
    public void LessonsTenNeedsTenDistinctLessons(int passedLessons, bool expected)
    {
        var snapshot = Empty with { DistinctPassedLessonsCount = passedLessons };

        Assert.Equal(
            expected,
            AchievementEvaluator.Earned([], snapshot).Contains("lessons_10"));
    }

    [Theory]
    [InlineData(49, false)]
    [InlineData(50, true)]
    public void CorrectFiftyNeedsFiftyAnswers(int correctAnswers, bool expected)
    {
        var snapshot = Empty with { CorrectAnswersCount = correctAnswers };

        Assert.Equal(
            expected,
            AchievementEvaluator.Earned([], snapshot).Contains("correct_50"));
    }

    [Theory]
    [InlineData(6, false, false)]
    [InlineData(7, true, false)]
    [InlineData(29, true, false)]
    [InlineData(30, true, true)]
    public void StreaksUnlockAtSevenAndThirty(
        int streak,
        bool sevenExpected,
        bool thirtyExpected)
    {
        var snapshot = Empty with { CurrentStreak = streak };
        var earned = AchievementEvaluator.Earned([], snapshot);

        Assert.Equal(sevenExpected, earned.Contains("streak_7"));
        Assert.Equal(thirtyExpected, earned.Contains("streak_30"));
    }

    [Theory]
    [InlineData(499, false, false)]
    [InlineData(500, true, false)]
    [InlineData(1999, true, false)]
    [InlineData(2000, true, true)]
    public void XpMilestonesUnlockAtFiveHundredAndTwoThousand(
        int totalXp,
        bool fiveHundredExpected,
        bool twoThousandExpected)
    {
        var snapshot = Empty with { TotalXp = totalXp };
        var earned = AchievementEvaluator.Earned([], snapshot);

        Assert.Equal(fiveHundredExpected, earned.Contains("xp_500"));
        Assert.Equal(twoThousandExpected, earned.Contains("xp_2000"));
    }

    [Fact]
    public void AlreadyEarnedCodesAreNotReturnedTwice()
    {
        var snapshot = Empty with
        {
            HasAnyPassedLesson = true,
            TotalXp = 500
        };

        var earned = AchievementEvaluator.Earned(["first_lesson"], snapshot);

        Assert.Equal(["xp_500"], earned);
    }

    [Fact]
    public void FullyEarnedUserGetsNothingBack()
    {
        var snapshot = Empty with
        {
            HasAnyPassedLesson = true,
            HasPerfectLesson = true,
            DistinctPassedLessonsCount = 20,
            CorrectAnswersCount = 100,
            CurrentStreak = 40,
            TotalXp = 5000
        };

        var everything = AchievementCatalog.All.Select(item => item.Code).ToList();

        Assert.Empty(AchievementEvaluator.Earned(everything, snapshot));
    }

    [Fact]
    public void ResultIsIndependentOfInputOrderAndRepeats()
    {
        var snapshot = Empty with
        {
            HasAnyPassedLesson = true,
            HasPerfectLesson = true,
            TotalXp = 500
        };

        var unordered = AchievementEvaluator.Earned(
            ["xp_500", "first_lesson", "xp_500"],
            snapshot);
        var ordered = AchievementEvaluator.Earned(
            ["first_lesson", "xp_500"],
            snapshot);

        Assert.Equal(ordered, unordered);
        Assert.Equal(["perfect_lesson"], unordered);
    }

    [Fact]
    public void InputCollectionIsNotMutated()
    {
        var alreadyEarned = new List<string> { "first_lesson" };
        var snapshot = Empty with { HasAnyPassedLesson = true, TotalXp = 500 };

        AchievementEvaluator.Earned(alreadyEarned, snapshot);

        Assert.Equal(["first_lesson"], alreadyEarned);
    }
}
