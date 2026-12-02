using FluentValidation;

namespace TecnmInventario.Api.Features.Software.OperatingSystems.RegisterAssetOs;

public class RegisterAssetOsValidator : AbstractValidator<RegisterAssetOsCommand>
{
    public RegisterAssetOsValidator()
    {
        // Longitudes de database.sql: asset_os_history.os_name varchar(120), os_version varchar(60).
        RuleFor(x => x.OsName)
            .NotEmpty().WithMessage("Indica el sistema operativo (p. ej. Windows 11 Pro).")
            .MaximumLength(120);
        RuleFor(x => x.OsVersion).MaximumLength(60);
        RuleFor(x => x.InstalledAt)
            .Must(d => d!.Value <= DateTime.UtcNow.AddDays(1))
            .When(x => x.InstalledAt is not null)
            .WithMessage("La fecha de instalación no puede estar en el futuro.");
    }
}
