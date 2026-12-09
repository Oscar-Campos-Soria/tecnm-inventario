using FluentValidation;
using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Data;

namespace TecnmInventario.Api.Modules.Licenses;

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

public class CreateLicenseValidator : AbstractValidator<CreateLicenseCommand>
{
    public CreateLicenseValidator(TecnmInventarioDbContext context)
    {
        RuleFor(x => x.SoftwareId)
            .MustAsync((id, ct) => context.Softwares.AnyAsync(s => s.SoftwareId == id, ct))
            .WithMessage("El programa no existe.");

        RuleFor(x => x.LicenseTypeId)
            .MustAsync((id, ct) => context.LicenseTypes.AnyAsync(t => t.LicenseTypeId == id && !t.IsDeleted, ct))
            .WithMessage("El tipo de licencia no existe.");

        RuleFor(x => x.SupplierId)
            .MustAsync((id, ct) => context.Suppliers.AnyAsync(s => s.SupplierId == id, ct))
            .When(x => x.SupplierId is not null)
            .WithMessage("El proveedor no existe.");

        RuleFor(x => x.QuantityPurchased)
            .GreaterThanOrEqualTo(0).When(x => x.QuantityPurchased is not null)
            .WithMessage("La cantidad comprada no puede ser negativa.");

        RuleFor(x => x.ValidUntil)
            .GreaterThanOrEqualTo(x => x.ValidFrom)
            .When(x => x.ValidFrom is not null && x.ValidUntil is not null)
            .WithMessage("La fecha de vencimiento no puede ser anterior a la de inicio.");
    }
}

public class DeleteLicenseValidator : AbstractValidator<DeleteLicenseCommand>
{
    public DeleteLicenseValidator()
    {
        RuleFor(x => x.ExpectedVersion)
            .GreaterThan(0).WithMessage("Debe indicar la versión de la licencia que está eliminando.");
    }
}

public class EndLicenseAssignmentValidator : AbstractValidator<EndLicenseAssignmentCommand>
{
    public EndLicenseAssignmentValidator()
    {
        RuleFor(x => x.ExpectedVersion)
            .GreaterThan(0).WithMessage("Debe indicar la versión de la asignación que está liberando.");
    }
}

public class GetLicensesValidator : AbstractValidator<GetLicensesQuery>
{
    public GetLicensesValidator()
    {
        RuleFor(x => x.ExpiringInDays)
            .InclusiveBetween(0, 3650).When(x => x.ExpiringInDays is not null)
            .WithMessage("Los días para vencer deben estar entre 0 y 3650.");
    }
}

public class UpdateLicenseValidator : AbstractValidator<UpdateLicenseCommand>
{
    public UpdateLicenseValidator(TecnmInventarioDbContext context)
    {
        RuleFor(x => x.ExpectedVersion)
            .GreaterThan(0).WithMessage("Debe indicar la versión de la licencia que está editando.");

        RuleFor(x => x.LicenseTypeId)
            .MustAsync((id, ct) => context.LicenseTypes.AnyAsync(t => t.LicenseTypeId == id && !t.IsDeleted, ct))
            .WithMessage("El tipo de licencia no existe.");

        RuleFor(x => x.SupplierId)
            .MustAsync((id, ct) => context.Suppliers.AnyAsync(s => s.SupplierId == id, ct))
            .When(x => x.SupplierId is not null)
            .WithMessage("El proveedor no existe.");

        RuleFor(x => x.QuantityPurchased)
            .GreaterThanOrEqualTo(0).When(x => x.QuantityPurchased is not null)
            .WithMessage("La cantidad comprada no puede ser negativa.");

        RuleFor(x => x.ValidUntil)
            .GreaterThanOrEqualTo(x => x.ValidFrom)
            .When(x => x.ValidFrom is not null && x.ValidUntil is not null)
            .WithMessage("La fecha de vencimiento no puede ser anterior a la de inicio.");
    }
}
