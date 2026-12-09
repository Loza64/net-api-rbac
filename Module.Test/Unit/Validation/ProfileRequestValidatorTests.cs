using Module.Application.Contracts.Profile;
using Module.Application.Validators.Profile;

namespace Module.Test.Unit.Validation;

public class ProfileRequestValidatorTests
{
    [Fact]
    [Trait("Category", "negative")]
    public void UpdateProfileRequestValidator_rejects_invalid_email()
    {
        var validator = new UpdateProfileRequestValidator();
        var request = new UpdateProfileRequest("valid-user", "Test", "User", "invalid-email");

        var result = validator.Validate(request);

        Assert.Contains(result.Errors, error => error.PropertyName == nameof(UpdateProfileRequest.Email));
    }

    [Fact]
    [Trait("Category", "positive")]
    public void UpdateProfileRequestValidator_accepts_a_partial_update()
    {
        var validator = new UpdateProfileRequestValidator();

        var result = validator.Validate(new UpdateProfileRequest(Name: "Solo nombre"));

        Assert.True(result.IsValid);
    }
}
