using FourLingo.Application.Users;
using FourLingo.Application.Users.Validators;

namespace FourLingo.UnitTests.Users;

public sealed class UpdateProfileRequestValidatorTests
{
    private readonly UpdateProfileRequestValidator _validator = new();

    [Fact]
    public void EmptyRequestIsInvalid()
    {
        var result = _validator.Validate(
            new UpdateProfileRequest(null, null, null, null));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.PropertyName == "request");
    }

    [Fact]
    public void RequestIsValidWhenAllFieldsAreCorrect()
    {
        var request = new UpdateProfileRequest("Анна Х.", "Europe/Minsk", 80, 3);

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData("А")]
    [InlineData("")]
    public void DisplayNameIsInvalidWhenTooShort(string displayName)
    {
        var request = new UpdateProfileRequest(displayName, null, null, null);

        var result = _validator.Validate(request);

        Assert.False(result.IsValid);
        Assert.Contains(
            result.Errors,
            error => error.PropertyName == nameof(UpdateProfileRequest.DisplayName));
    }

    [Theory]
    [InlineData("Mars/Olympus")]
    [InlineData("Not/AZone")]
    public void TimeZoneIsInvalidWhenUnknown(string timeZone)
    {
        var request = new UpdateProfileRequest(null, timeZone, null, null);

        var result = _validator.Validate(request);

        Assert.False(result.IsValid);
        Assert.Contains(
            result.Errors,
            error => error.PropertyName == nameof(UpdateProfileRequest.TimeZone));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(205)]
    [InlineData(75)]
    public void DailyGoalIsInvalidWhenOutOfRangeOrNotMultipleOfTen(int dailyGoalXp)
    {
        var request = new UpdateProfileRequest(null, null, dailyGoalXp, null);

        var result = _validator.Validate(request);

        Assert.False(result.IsValid);
        Assert.Contains(
            result.Errors,
            error => error.PropertyName == nameof(UpdateProfileRequest.DailyGoalXp));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public void LevelIsInvalidWhenOutOfRange(int level)
    {
        var request = new UpdateProfileRequest(null, null, null, level);

        var result = _validator.Validate(request);

        Assert.False(result.IsValid);
        Assert.Contains(
            result.Errors,
            error => error.PropertyName == nameof(UpdateProfileRequest.Level));
    }
}
