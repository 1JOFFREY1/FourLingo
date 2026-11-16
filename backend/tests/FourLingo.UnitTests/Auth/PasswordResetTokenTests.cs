using FourLingo.Application.Auth;

namespace FourLingo.UnitTests.Auth;

public sealed class PasswordResetTokenTests
{
    [Fact]
    public void WrappedTokenCanBeUnwrapped()
    {
        var expiresAt = DateTimeOffset.UtcNow.AddMinutes(30);

        var wrapped = PasswordResetToken.Wrap("identity-token", expiresAt);

        Assert.True(PasswordResetToken.TryUnwrap(
            wrapped,
            out var token,
            out var parsedExpiresAt));
        Assert.Equal("identity-token", token);
        Assert.Equal(expiresAt.ToUnixTimeSeconds(), parsedExpiresAt.ToUnixTimeSeconds());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("no-expiry")]
    [InlineData("|123")]
    [InlineData("token|")]
    [InlineData("token|not-a-number")]
    public void InvalidTokenCannotBeUnwrapped(string? wrapped)
    {
        Assert.False(PasswordResetToken.TryUnwrap(
            wrapped,
            out _,
            out _));
    }
}
