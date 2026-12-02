using FluentValidation;
using TecnmInventario.Api.Common.Domain;

namespace TecnmInventario.Api.Features.Components.UpdateComponent;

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
