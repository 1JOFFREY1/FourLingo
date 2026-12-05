using FourLingo.Application.Srs;

namespace FourLingo.UnitTests.Srs;

public sealed class SrsCalculatorTests
{
    // The four rows of the §4.3 table plus its monotonicity and rounding notes.
    [Theory]
    [InlineData(SrsGrade.Again, 2.5, 10, 4, 0, 1, 2.30)]
    [InlineData(SrsGrade.Hard, 2.5, 10, 2, 3, 12, 2.35)]
    [InlineData(SrsGrade.Good, 2.5, 10, 4, 5, 25, 2.50)]
    [InlineData(SrsGrade.Easy, 2.5, 10, 4, 5, 33, 2.65)]
    public void EachGradeFollowsTheContractRow(
        SrsGrade grade,
        double ease,
        int intervalDays,
        int repetitions,
        int expectedRepetitions,
        int expectedIntervalDays,
        double expectedEase)
    {
        var calculation = SrsCalculator.Calculate(
            grade,
            (decimal)ease,
            intervalDays,
            repetitions);

        Assert.Equal(expectedRepetitions, calculation.Repetitions);
        Assert.Equal(expectedIntervalDays, calculation.IntervalDays);
        Assert.Equal((decimal)expectedEase, calculation.Ease);
    }

    [Theory]
    [InlineData(SrsGrade.Good, 2.5, 10, 1, 2, 10)]
    [InlineData(SrsGrade.Easy, 2.5, 10, 1, 2, 10)]
    public void FixedRepetitionBranchesNeverShortenALongInterval(
        SrsGrade grade,
        double ease,
        int intervalDays,
        int repetitions,
        int expectedRepetitions,
        int expectedIntervalDays)
    {
        var calculation = SrsCalculator.Calculate(
            grade,
            (decimal)ease,
            intervalDays,
            repetitions);

        // repetitions 1 -> 2 would give the fixed 6 days; the stored interval
        // is the floor, so the card keeps its 10 days (§4.3).
        Assert.Equal(expectedRepetitions, calculation.Repetitions);
        Assert.Equal(expectedIntervalDays, calculation.IntervalDays);
    }

    [Theory]
    [InlineData(2, 15)]
    [InlineData(5, 15)]
    public void GoodGrowsByEaseAfterTheFixedBranches(
        int repetitionsBefore,
        int expectedIntervalDays)
    {
        var calculation = SrsCalculator.Calculate(
            SrsGrade.Good,
            SrsCalculator.InitialEase,
            intervalDays: 6,
            repetitions: repetitionsBefore);

        Assert.Equal(repetitionsBefore + 1, calculation.Repetitions);
        Assert.Equal(expectedIntervalDays, calculation.IntervalDays);
    }

    [Fact]
    public void GoodUsesSixDaysOnTheSecondRepetition()
    {
        var calculation = SrsCalculator.Calculate(
            SrsGrade.Good,
            SrsCalculator.InitialEase,
            intervalDays: 1,
            repetitions: 1);

        Assert.Equal(2, calculation.Repetitions);
        Assert.Equal(6, calculation.IntervalDays);
        Assert.Equal(SrsCalculator.InitialEase, calculation.Ease);
    }

    [Fact]
    public void EasyAppliesTheBonusToTheEaseMultiplier()
    {
        var calculation = SrsCalculator.Calculate(
            SrsGrade.Easy,
            SrsCalculator.InitialEase,
            intervalDays: 6,
            repetitions: 2);

        Assert.Equal(3, calculation.Repetitions);
        // 6 * 2.5 * 1.3 = 19.5 -> 20 (half away from zero).
        Assert.Equal(20, calculation.IntervalDays);
        Assert.Equal(2.65m, calculation.Ease);
    }

    [Fact]
    public void GoodRoundsHalfAwayFromZero()
    {
        var calculation = SrsCalculator.Calculate(
            SrsGrade.Good,
            2.5m,
            intervalDays: 5,
            repetitions: 3);

        // 5 * 2.5 = 12.5 -> 13, not the banker's 12.
        Assert.Equal(13, calculation.IntervalDays);
        Assert.Equal(4, calculation.Repetitions);
    }

    [Fact]
    public void AgainResetsRepetitionsAndIntervalButKeepsEaseBounded()
    {
        var calculation = SrsCalculator.Calculate(
            SrsGrade.Again,
            SrsCalculator.MinEase,
            intervalDays: 40,
            repetitions: 7);

        Assert.Equal(0, calculation.Repetitions);
        Assert.Equal(1, calculation.IntervalDays);
        Assert.Equal(SrsCalculator.MinEase, calculation.Ease);
    }

    [Fact]
    public void EaseNeverDropsBelowTheLowerBound()
    {
        var calculation = SrsCalculator.Calculate(
            SrsGrade.Hard,
            SrsCalculator.MinEase,
            intervalDays: 40,
            repetitions: 2);

        Assert.Equal(SrsCalculator.MinEase, calculation.Ease);
        Assert.Equal(48, calculation.IntervalDays);
    }

    [Fact]
    public void EaseNeverGrowsAboveTheUpperBound()
    {
        var calculation = SrsCalculator.Calculate(
            SrsGrade.Easy,
            SrsCalculator.MaxEase,
            intervalDays: 20,
            repetitions: 3);

        Assert.Equal(SrsCalculator.MaxEase, calculation.Ease);
        // 20 * 2.8 * 1.3 = 72.8 -> 73.
        Assert.Equal(73, calculation.IntervalDays);
    }

    [Fact]
    public void HardNeverProducesAnIntervalBelowOneDay()
    {
        var calculation = SrsCalculator.Calculate(
            SrsGrade.Hard,
            SrsCalculator.InitialEase,
            intervalDays: 1,
            repetitions: 0);

        // 1 * 1.2 = 1.2 -> 1: the first interval stays at the minimum.
        Assert.Equal(1, calculation.IntervalDays);
        Assert.Equal(1, calculation.Repetitions);
        Assert.Equal(2.35m, calculation.Ease);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void IntervalBelowOneDayIsRejected(int intervalDays)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SrsCalculator.Calculate(
                SrsGrade.Good,
                SrsCalculator.InitialEase,
                intervalDays,
                repetitions: 0));
    }

    [Fact]
    public void NegativeRepetitionsAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SrsCalculator.Calculate(
                SrsGrade.Good,
                SrsCalculator.InitialEase,
                intervalDays: 1,
                repetitions: -1));
    }

    [Theory]
    [InlineData("again", SrsGrade.Again)]
    [InlineData("hard", SrsGrade.Hard)]
    [InlineData("good", SrsGrade.Good)]
    [InlineData("easy", SrsGrade.Easy)]
    [InlineData(" Good ", SrsGrade.Good)]
    public void GradeParserAcceptsTheDocumentedValues(string value, SrsGrade expected)
    {
        Assert.True(SrsGradeParser.TryParse(value, out var grade));
        Assert.Equal(expected, grade);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("perfect")]
    [InlineData("5")]
    public void GradeParserRejectsEverythingElse(string? value)
    {
        Assert.False(SrsGradeParser.TryParse(value, out _));
    }
}