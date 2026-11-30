using FluentValidation;

namespace TecnmInventario.Api.Features.Users.RevokePermission;

public class RevokePermissionValidator : AbstractValidator<RevokePermissionCommand>
{
    public RevokePermissionValidator()
    {
        RuleFor(x => x.ExpectedVersion)
            .GreaterThan(0).WithMessage("Debe indicar la versión de la delegación que va a retirar.");
    }
}
