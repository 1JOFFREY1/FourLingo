using FourLingo.Application.Progress;

namespace FourLingo.UnitTests.Progress;

public sealed class XpCalculatorTests
{
    // The three contract examples of §3.2, with their §3.3 repeat values.
    [Theory]
    [InlineData(5, 5, 100, true, 60)]
    [InlineData(5, 3, 80, true, 50)]
    [InlineData(5, 3, 40, false, 15)]
    public void ContractExamplesArePaidAsDocumented(
        int exerciseCount,
        int correctCount,
        int score,
        bool passed,
        int expected)
    {
        Assert.Equal(
            expected,
            XpCalculator.Calculate(exerciseCount, correctCount, score, passed, isRepeat: false));
    }

    [Theory]
    [InlineData(5, 5, 100, true, 30)]
    [InlineData(5, 3, 80, true, 25)]
    [InlineData(5, 3, 40, false, 7)]
    public void RepeatPaysHalfRoundedDown(
        int exerciseCount,
        int correctCount,
        int score,
        bool passed,
        int expected)
    {
        Assert.Equal(
            expected,
            XpCalculator.Calculate(exerciseCount, correctCount, score, passed, isRepeat: true));
    }

    [Theory]
    [InlineData(5, 5, 100)]
    [InlineData(10, 10, 100)]
    [InlineData(1, 1, 100)]
    public void PerfectAttemptPaysTwelvePerExercise(int exerciseCount, int correctCount, int score)
    {
        Assert.Equal(
            exerciseCount * 12,
            XpCalculator.Calculate(exerciseCount, correctCount, score, passed: true, isRepeat: false));
    }

    [Theory]
    [InlineData(60)]
    [InlineData(61)]
    [InlineData(99)]
    public void PassedBelowPerfectPaysTenPerExercise(int score)
    {
        Assert.Equal(
            50,
            XpCalculator.Calculate(5, 5, score, passed: true, isRepeat: false));
    }

    [Theory]
    [InlineData(59)]
    [InlineData(0)]
    public void FailedAttemptPaysFivePerCorrectAnswer(int score)
    {
        Assert.Equal(
            15,
            XpCalculator.Calculate(5, 3, score, passed: false, isRepeat: false));
    }

    [Fact]
    public void FailedAttemptNeverPaysMoreThanTheLessonIsWorth()
    {
        // 5 correct answers on a 3-exercise lesson: clamped to 3 * 5 = 15.
        Assert.Equal(
            15,
            XpCalculator.Calculate(3, 5, 40, passed: false, isRepeat: false));
    }

    [Fact]
    public void CorrectCountAboveExerciseCountIsClampedForFailures()
    {
        Assert.Equal(
            10,
            XpCalculator.Calculate(2, 50, 0, passed: false, isRepeat: false));
    }

    [Fact]
    public void PassedFlagWithLowScoreIsPaidAsFailure()
    {
        // Contradictory input: the failure branch wins, so a wrong flag cannot
        // be turned into pass-level XP.
        Assert.Equal(
            10,
            XpCalculator.Calculate(5, 2, 30, passed: true, isRepeat: false));
    }

    [Fact]
    public void EmptyLessonPaysNothing()
    {
        Assert.Equal(
            0,
            XpCalculator.Calculate(0, 0, 100, passed: true, isRepeat: false));
    }

    [Fact]
    public void NegativeExerciseCountThrows()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => XpCalculator.Calculate(-1, 0, 100, passed: true, isRepeat: false));
    }

    [Fact]
    public void NegativeCorrectCountThrows()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => XpCalculator.Calculate(5, -1, 100, passed: true, isRepeat: false));
    }
}
