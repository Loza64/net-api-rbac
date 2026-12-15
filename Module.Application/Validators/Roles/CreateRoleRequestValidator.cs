using FluentValidation;
using Module.Application.Contracts.Roles;
using Module.Domain.Constants;

namespace Module.Application.Validators.Roles;

public class CreateRoleRequestValidator : AbstractValidator<CreateRoleRequest>
{
    public CreateRoleRequestValidator()
    {
        RuleFor(x => x.Name).RoleName();
        RuleFor(x => x.Level).InclusiveBetween(RoleLevels.Min, RoleLevels.MaxAssignable)
            .WithMessage($"El nivel debe estar entre {RoleLevels.Min} y {RoleLevels.MaxAssignable}.");
        RuleFor(x => x.Permissions)
            .Must(permissions => permissions is null || permissions.Count <= 500)
            .WithMessage("La lista de permisos no puede exceder 500 elementos.");
        RuleForEach(x => x.Permissions).ChildRules(permission =>
            permission.RuleFor(item => item.Id).EntityId());
    }
}
