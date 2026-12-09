using Module.Application.Contracts.Auth;
using Module.Application.Contracts.Profile;
using Module.Application.Validators.Auth;
using Module.Application.Validators.Profile;

namespace Module.Test.Unit.Validation;

public class AuthenticationRequestValidatorTests
{
    [Fact]
    [Trait("Category", "positive")]
    public void RegisterRequestValidator_accepts_valid_registration()
    {
        var validator = new RegisterRequestValidator();
        var request = new RegisterRequest("test.user", "test@example.com", "StrongPass1", "Test", "User");

        var result = validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Theory]
    [Trait("Category", "negative")]
    [Trait("Category", "boundary")]
    [InlineData("", "not-an-email", "weak", "", "", nameof(RegisterRequest.Username))]
    [InlineData("ab", "test@example.com", "StrongPass1", "Test", "User", nameof(RegisterRequest.Username))]
    [InlineData("valid-user", "test@example.com", "weak", "Test", "User", nameof(RegisterRequest.Password))]
    public void RegisterRequestValidator_rejects_invalid_registration(
        string username, string email, string password, string name, string surname, string expectedProperty)
    {
        var validator = new RegisterRequestValidator();
        var request = new RegisterRequest(username, email, password, name, surname);

        var result = validator.Validate(request);

        Assert.Contains(result.Errors, error => error.PropertyName == expectedProperty);
    }

    [Fact]
    [Trait("Category", "negative")]
    [Trait("Category", "boundary")]
    public void LoginRequestValidator_requires_username_and_password()
    {
        var validator = new LoginRequestValidator();
        var request = new LoginRequest("", "");

        var result = validator.Validate(request);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(LoginRequest.Username));
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(LoginRequest.Password));
    }

    [Fact]
    [Trait("Category", "negative")]
    [Trait("Category", "boundary")]
    public void Refresh_and_logout_validators_require_token()
    {
        var refreshValidator = new RefreshRequestValidator();
        var logoutValidator = new LogoutRequestValidator();
        var refreshRequest = new RefreshRequest("");
        var logoutRequest = new LogoutRequest("");

        var refreshResult = refreshValidator.Validate(refreshRequest);
        var logoutResult = logoutValidator.Validate(logoutRequest);

        Assert.Contains(refreshResult.Errors, error => error.PropertyName == nameof(RefreshRequest.RefreshToken));
        Assert.Contains(logoutResult.Errors, error => error.PropertyName == nameof(LogoutRequest.RefreshToken));
    }

    [Fact]
    [Trait("Category", "negative")]
    public void ChangePasswordRequestValidator_requires_matching_strong_passwords()
    {
        var validator = new ChangePasswordRequestValidator();
        var request = new ChangePasswordRequest("OldPassword1", "weak", "not-matching");

        var result = validator.Validate(request);

        Assert.Contains(result.Errors, error => error.PropertyName == nameof(ChangePasswordRequest.NewPassword));
        Assert.Contains(result.Errors, error => error.PropertyName == nameof(ChangePasswordRequest.ConfirmNewPassword));
    }
}
