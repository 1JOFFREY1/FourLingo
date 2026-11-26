using FourLingo.Application.Progress;

namespace FourLingo.UnitTests.Progress;

public sealed class LevelCalculatorTests
{
    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 100)]
    [InlineData(3, 300)]
    [InlineData(4, 600)]
    [InlineData(5, 1000)]
    [InlineData(6, 1500)]
    [InlineData(10, 4500)]
    public void ThresholdMatchesTheContractTable(int level, int expected)
    {
        Assert.Equal(expected, LevelCalculator.ThresholdFor(level));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(99, 1)]
    [InlineData(100, 2)]
    [InlineData(299, 2)]
    [InlineData(300, 3)]
    [InlineData(599, 3)]
    [InlineData(600, 4)]
    [InlineData(999, 4)]
    [InlineData(1000, 5)]
    [InlineData(1499, 5)]
    [InlineData(1500, 6)]
    [InlineData(4499, 9)]
    [InlineData(4500, 10)]
    public void LevelForFollowsTheThresholds(int totalXp, int expected)
    {
        Assert.Equal(expected, LevelCalculator.LevelFor(totalXp));
    }

    [Theory]
    [InlineData(0, 100)]
    [InlineData(99, 100)]
    [InlineData(100, 300)]
    [InlineData(299, 300)]
    [InlineData(300, 600)]
    [InlineData(1500, 2100)]
    public void NextLevelXpIsTheThresholdOfTheFollowingLevel(int totalXp, int expected)
    {
        Assert.Equal(expected, LevelCalculator.NextLevelXp(totalXp));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(50, 50)]
    [InlineData(99, 99)]
    [InlineData(100, 0)]
    [InlineData(200, 50)]
    [InlineData(299, 99)]
    [InlineData(300, 0)]
    [InlineData(450, 50)]
    public void LevelProgressPercentRoundsDown(int totalXp, int expected)
    {
        Assert.Equal(expected, LevelCalculator.LevelProgressPercent(totalXp));
    }

    [Fact]
    public void LevelProgressPercentNeverReachesOneHundred()
    {
        // 99% is the last value before the level changes: reaching the next
        // threshold is a level-up, not a full bar of the current level.
        for (var totalXp = 0; totalXp < 5000; totalXp++)
        {
            var percent = LevelCalculator.LevelProgressPercent(totalXp);

            Assert.InRange(percent, 0, 99);
        }
    }

    [Fact]
    public void LevelBelowOneThrows()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => LevelCalculator.ThresholdFor(0));
    }

    [Fact]
    public void NegativeTotalXpThrows()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => LevelCalculator.LevelFor(-1));
    }

    [Fact]
    public void LargeTotalXpIsClampedInsteadOfOverflowing()
    {
        Assert.True(LevelCalculator.NextLevelXp(int.MaxValue) > 0);
    }
}
