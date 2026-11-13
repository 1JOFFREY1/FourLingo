using FourLingo.Application.Auth;
using FourLingo.Application.Auth.Validators;

namespace FourLingo.UnitTests.Auth;

public sealed class ResetPasswordRequestValidatorTests
{
    private readonly ResetPasswordRequestValidator _validator = new();

    [Theory]
    [InlineData("short1")]
    [InlineData("onlyletters")]
    [InlineData("12345678")]
    public void NewPasswordIsInvalidWhenPolicyIsViolated(string password)
    {
        var request = new ResetPasswordRequest(
            "student@example.com",
            "token",
            password);

        var result = _validator.Validate(request);

        Assert.False(result.IsValid);
        Assert.Contains(
            result.Errors,
            error => error.PropertyName == nameof(ResetPasswordRequest.NewPassword));
    }

    [Fact]
    public void TokenIsRequired()
    {
        var request = new ResetPasswordRequest(
            "student@example.com",
            string.Empty,
            "NewPassw0rd");

        var result = _validator.Validate(request);

        Assert.False(result.IsValid);
        Assert.Contains(
            result.Errors,
            error => error.PropertyName == nameof(ResetPasswordRequest.Token));
    }

    [Fact]
    public void RequestIsValidWhenFieldsAreCorrect()
    {
        var request = new ResetPasswordRequest(
            "student@example.com",
            "token",
            "NewPassw0rd");

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }
}
