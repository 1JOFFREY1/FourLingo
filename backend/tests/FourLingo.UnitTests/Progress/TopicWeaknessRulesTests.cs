using FourLingo.Application.Progress;

namespace FourLingo.UnitTests.Progress;

public sealed class TopicWeaknessRulesTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(4, 0)]
    [InlineData(4, 59)]
    public void FewerThanFiveAnswersIsNeverWeak(int answeredCount, int accuracyPercent)
    {
        Assert.False(TopicWeaknessRules.IsWeak(answeredCount, accuracyPercent));
    }

    [Theory]
    [InlineData(5, 0)]
    [InlineData(5, 59)]
    [InlineData(6, 40)]
    public void EnoughAnswersBelowSixtyIsWeak(int answeredCount, int accuracyPercent)
    {
        Assert.True(TopicWeaknessRules.IsWeak(answeredCount, accuracyPercent));
    }

    [Theory]
    [InlineData(5, 60)]
    [InlineData(5, 61)]
    [InlineData(10, 100)]
    public void AccuracyAtOrAboveSixtyIsNotWeak(int answeredCount, int accuracyPercent)
    {
        Assert.False(TopicWeaknessRules.IsWeak(answeredCount, accuracyPercent));
    }

    [Fact]
    public void ConstantsMatchTheContract()
    {
        Assert.Equal(5, TopicWeaknessRules.MinAnsweredCount);
        Assert.Equal(60, TopicWeaknessRules.WeakAccuracyThreshold);
    }

    [Fact]
    public void ReasonUsesTheSharedThreshold()
    {
        Assert.Equal(
            "Точность 50% по теме «Вежливые формы» — ниже порога 60%",
            TopicWeaknessRules.DescribeWeakness("Вежливые формы", 50));
    }
}
