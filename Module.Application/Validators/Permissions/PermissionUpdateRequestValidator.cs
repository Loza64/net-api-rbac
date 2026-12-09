using FluentValidation;
using Module.Application.Contracts.Permissions;

namespace Module.Application.Validators.Permissions;

public sealed class PermissionUpdateRequestValidator : AbstractValidator<PermissionUpdateRequest>
{
    public PermissionUpdateRequestValidator()
    {
        RuleFor(request => request.Title)
            .NotEmpty().WithMessage("El título es obligatorio.")
            .Length(3, 100).WithMessage("El título debe tener entre 3 y 100 caracteres.");
    }
}
