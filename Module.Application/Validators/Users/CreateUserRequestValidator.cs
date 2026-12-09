using FluentValidation;
using Module.Application.Contracts.Users;

namespace Module.Application.Validators.Users;

public class CreateUserRequestValidator : AbstractValidator<CreateUserRequest>
{
    public CreateUserRequestValidator()
    {
        RuleFor(x => x.Username).Username();
        RuleFor(x => x.Email).Email();
        RuleFor(x => x.Password).StrongPassword();
        RuleFor(x => x.Name).PersonName("nombre");
        RuleFor(x => x.Surname).PersonName("apellido");
        RuleFor(x => x.Role).NotNull().WithMessage("El rol es obligatorio.");
        RuleFor(x => x.Role.Id).EntityId().When(x => x.Role is not null);
        RuleFor(x => x.Photo!.Id).EntityId().When(x => x.Photo is not null);
    }
}
