using FluentValidation;

namespace TecnmInventario.Api.Features.Software.Licenses.AssignLicense;

public class AssignLicenseValidator : AbstractValidator<AssignLicenseCommand>
{
    public AssignLicenseValidator()
    {
        RuleFor(x => x)
            .Must(x => (x.AssetId is > 0) ^ (x.UserId is > 0))
            .WithMessage("Indica el equipo o la persona que usará la licencia (solo uno).")
            .WithName("AssetId");
    }
}
