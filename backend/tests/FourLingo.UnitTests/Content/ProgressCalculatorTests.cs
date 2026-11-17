using FourLingo.Application.Content;

namespace FourLingo.UnitTests.Content;

public sealed class ProgressCalculatorTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, 5)]
    public void EmptyProgressIsZero(int completed, int total)
    {
        Assert.Equal(0, ProgressCalculator.Percent(completed, total));
    }

    [Theory]
    [InlineData(1, 3, 33)]
    [InlineData(2, 3, 66)]
    [InlineData(1, 6, 16)]
    [InlineData(5, 6, 83)]
    public void ProgressRoundsDown(int completed, int total, int expected)
    {
        Assert.Equal(expected, ProgressCalculator.Percent(completed, total));
    }

    [Theory]
    [InlineData(3, 3)]
    [InlineData(10, 10)]
    public void FullyCompletedCourseIsOneHundred(int completed, int total)
    {
        Assert.Equal(100, ProgressCalculator.Percent(completed, total));
    }

    [Fact]
    public void TotalCannotBeNegative()
    {
        Assert.Equal(0, ProgressCalculator.Percent(0, -2));
    }
}
