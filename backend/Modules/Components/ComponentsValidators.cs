using FluentValidation;
using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Common.Domain;
using TecnmInventario.Api.Data;

namespace TecnmInventario.Api.Modules.Components;

public class AddComponentValidator : AbstractValidator<AddComponentCommand>
{
    public AddComponentValidator(TecnmInventarioDbContext context)
    {
        RuleFor(x => x.ComponentTypeId)
            .MustAsync((id, ct) => context.ComponentTypes.AnyAsync(t => t.ComponentTypeId == id && !t.IsDeleted, ct))
            .WithMessage("El tipo de componente no existe.");

        RuleFor(x => x.Description).MaximumLength(DbFieldLengths.Components.Description);
        RuleFor(x => x.SerialNumber).MaximumLength(DbFieldLengths.Components.SerialNumber);

        RuleFor(x => x)
            .Must(x => !string.IsNullOrWhiteSpace(x.Description) || !string.IsNullOrWhiteSpace(x.SerialNumber))
            .WithMessage("Describe el componente (marca, modelo, capacidad) o indica su número de serie.")
            .WithName("Description");

        RuleFor(x => x.InstalledAt)
            .Must(d => d!.Value <= DateTime.UtcNow.AddDays(1))
            .When(x => x.InstalledAt is not null)
            .WithMessage("La fecha de instalación no puede estar en el futuro.");
    }
}

public class DeleteComponentValidator : AbstractValidator<DeleteComponentCommand>
{
    public DeleteComponentValidator()
    {
        RuleFor(x => x.ExpectedVersion)
            .GreaterThan(0).WithMessage("Debe indicar la versión del componente que está eliminando.");
    }
}

public class RemoveComponentValidator : AbstractValidator<RemoveComponentCommand>
{
    public RemoveComponentValidator()
    {
        RuleFor(x => x.ExpectedVersion)
            .GreaterThan(0).WithMessage("Debe indicar la versión del componente que está retirando.");

        RuleFor(x => x.RemovedAt)
            .Must(d => d!.Value <= DateTime.UtcNow.AddDays(1))
            .When(x => x.RemovedAt is not null)
            .WithMessage("La fecha de retiro no puede estar en el futuro.");
    }
}

public class ReplaceComponentValidator : AbstractValidator<ReplaceComponentCommand>
{
    public ReplaceComponentValidator()
    {
        RuleFor(x => x.ExpectedVersion)
            .GreaterThan(0).WithMessage("Debe indicar la versión del componente que está reemplazando.");

        RuleFor(x => x.Description).MaximumLength(DbFieldLengths.Components.Description);
        RuleFor(x => x.SerialNumber).MaximumLength(DbFieldLengths.Components.SerialNumber);

        RuleFor(x => x)
            .Must(x => !string.IsNullOrWhiteSpace(x.Description) || !string.IsNullOrWhiteSpace(x.SerialNumber))
            .WithMessage("Describe el componente (marca, modelo, capacidad) o indica su número de serie.")
            .WithName("Description");

        RuleFor(x => x.ReplacedAt)
            .Must(d => d!.Value <= DateTime.UtcNow.AddDays(1))
            .When(x => x.ReplacedAt is not null)
            .WithMessage("La fecha del cambio no puede estar en el futuro.");
    }
}

public class UpdateComponentValidator : AbstractValidator<UpdateComponentCommand>
{
    public UpdateComponentValidator()
    {
        RuleFor(x => x.ExpectedVersion)
            .GreaterThan(0).WithMessage("Debe indicar la versión del componente que está editando.");

        RuleFor(x => x.Description).MaximumLength(DbFieldLengths.Components.Description);
        RuleFor(x => x.SerialNumber).MaximumLength(DbFieldLengths.Components.SerialNumber);

        RuleFor(x => x)
            .Must(x => !string.IsNullOrWhiteSpace(x.Description) || !string.IsNullOrWhiteSpace(x.SerialNumber))
            .WithMessage("Describe el componente (marca, modelo, capacidad) o indica su número de serie.")
            .WithName("Description");

        RuleFor(x => x.InstalledAt)
            .Must(d => d <= DateTime.UtcNow.AddDays(1))
            .WithMessage("La fecha de instalación no puede estar en el futuro.");
    }
}
