using FluentValidation;
using Module.Application.Contracts.Profile;

namespace Module.Application.Validators.Profile;

public class UpdateProfileRequestValidator : AbstractValidator<UpdateProfileRequest>
{
    public UpdateProfileRequestValidator()
    {
        RuleFor(x => x.Username!).Username().When(x => x.Username is not null);
        RuleFor(x => x.Email!).Email().When(x => x.Email is not null);
        RuleFor(x => x.Name!).PersonName("nombre").When(x => x.Name is not null);
        RuleFor(x => x.Surname!).PersonName("apellido").When(x => x.Surname is not null);
        RuleFor(x => x.Photo!.Id).EntityId().When(x => x.Photo is not null);
    }
}
