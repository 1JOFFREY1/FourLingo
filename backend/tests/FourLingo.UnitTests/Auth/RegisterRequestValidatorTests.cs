using FourLingo.Application.Auth;
using FourLingo.Application.Auth.Validators;

namespace FourLingo.UnitTests.Auth;

public sealed class RegisterRequestValidatorTests
{
    private readonly RegisterRequestValidator _validator = new();

    [Theory]
    [InlineData("")]
    [InlineData("not-an-email")]
    [InlineData("student@")]
    public void EmailIsInvalidWhenFormatIsWrong(string email)
    {
        var request = new RegisterRequest(email, "Passw0rd123", "Анна");

        var result = _validator.Validate(request);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(RegisterRequest.Email));
    }

    [Theory]
    [InlineData("short1")]
    [InlineData("onlyletters")]
    [InlineData("12345678")]
    public void PasswordIsInvalidWhenPolicyIsViolated(string password)
    {
        var request = new RegisterRequest("student@example.com", password, "Анна");

        var result = _validator.Validate(request);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(RegisterRequest.Password));
    }

    [Theory]
    [InlineData("")]
    [InlineData("А")]
    public void DisplayNameIsInvalidWhenTooShort(string displayName)
    {
        var request = new RegisterRequest("student@example.com", "Passw0rd123", displayName);

        var result = _validator.Validate(request);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(RegisterRequest.DisplayName));
    }

    [Fact]
    public void RequestIsValidWhenAllFieldsAreCorrect()
    {
        var request = new RegisterRequest("student@example.com", "Passw0rd123", "Анна");

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }
}
