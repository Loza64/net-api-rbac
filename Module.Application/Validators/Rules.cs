using FluentValidation;
using Module.Application.Common;

namespace Module.Application.Validators;

internal static class Rules
{
    public static IRuleBuilderOptions<T, string> Username<T>(this IRuleBuilder<T, string> r) =>
        r.NotEmpty().WithMessage("El usuario es obligatorio.")
            .Length(3, 50).WithMessage("El usuario debe tener entre 3 y 50 caracteres.")
            .Matches("^[a-zA-Z0-9_.-]+$")
            .WithMessage("El usuario solo puede contener letras, números, punto, guion y guion bajo.");

    public static IRuleBuilderOptions<T, string> Email<T>(this IRuleBuilder<T, string> r) =>
        r.NotEmpty().WithMessage("El email es obligatorio.")
            .EmailAddress().WithMessage("El email no es válido.")
            .MaximumLength(255).WithMessage("El email no puede superar 255 caracteres.");

    public static IRuleBuilderOptions<T, string> PersonName<T>(this IRuleBuilder<T, string> r, string label) =>
        r.NotEmpty().WithMessage($"El {label} es obligatorio.")
            .MaximumLength(100).WithMessage($"El {label} no puede superar 100 caracteres.");

    public static IRuleBuilderOptions<T, string> RoleName<T>(this IRuleBuilder<T, string> r) =>
        r.NotEmpty().WithMessage("El nombre del rol es obligatorio.")
            .Length(2, 50).WithMessage("El nombre del rol debe tener entre 2 y 50 caracteres.");

    public static IRuleBuilderOptions<T, long> EntityId<T>(this IRuleBuilder<T, long> r) =>
        r.GreaterThan(0).WithMessage("El id debe ser mayor que 0.");

    public static IRuleBuilderOptions<T, string> StrongPassword<T>(this IRuleBuilder<T, string> r) =>
        r.NotEmpty().WithMessage("La contraseña es obligatoria.")
            .Length(8, 72).WithMessage("La contraseña debe tener entre 8 y 72 caracteres.")
            .Matches("[A-Z]").WithMessage("Debe contener una mayúscula.")
            .Matches("[a-z]").WithMessage("Debe contener una minúscula.")
            .Matches("[0-9]").WithMessage("Debe contener un número.");

    public static IRuleBuilderOptions<T, int> Page<T>(this IRuleBuilder<T, int> r) =>
        r.GreaterThanOrEqualTo(1);

    public static IRuleBuilderOptions<T, int> PageSize<T>(this IRuleBuilder<T, int> r) =>
        r.InclusiveBetween(1, QueryableExtensions.MaxPageSize);

    public static IRuleBuilderOptions<T, string?> Search<T>(this IRuleBuilder<T, string?> r) =>
        r.MaximumLength(100);
}
