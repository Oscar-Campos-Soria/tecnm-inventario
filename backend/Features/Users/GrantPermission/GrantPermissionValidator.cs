using FluentValidation;

namespace TecnmInventario.Api.Features.Users.GrantPermission;

public class GrantPermissionValidator : AbstractValidator<GrantPermissionCommand>
{
    public GrantPermissionValidator()
    {
        RuleFor(x => x.PermissionCode)
            .NotEmpty().WithMessage("Indique el permiso que va a delegar.")
            .MaximumLength(80);
        RuleFor(x => x.ExpiresAt)
            .Must(d => d is null || d.Value.ToUniversalTime() > DateTime.UtcNow)
            .WithMessage("La fecha de vencimiento debe ser futura.");
        RuleFor(x => x.Notes)
            .MaximumLength(300).WithMessage("La nota admite hasta 300 caracteres.");
    }
}
