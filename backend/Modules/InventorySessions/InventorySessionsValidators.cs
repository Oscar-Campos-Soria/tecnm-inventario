using FluentValidation;
using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Common.Audit;
using TecnmInventario.Api.Common.Domain;
using TecnmInventario.Api.Common.Errors;
using TecnmInventario.Api.Common.Security;
using TecnmInventario.Api.Core.Entities;
using TecnmInventario.Api.Data;
using TecnmInventario.Api.Modules.Locations;

namespace TecnmInventario.Api.Modules.InventorySessions;

public class AdjustInventoryRecordValidator : AbstractValidator<AdjustInventoryRecordCommand>
{
    public AdjustInventoryRecordValidator()
    {
        RuleFor(x => x.ExpectedVersion)
            .GreaterThan(0).WithMessage("Debe indicar la versión del renglón que está viendo (expectedVersion).");
        RuleFor(x => x.Adjustment)
            .Must(a => a is not null && InventoryAdjustmentCodes.All.Contains(a))
            .WithMessage("Ajuste no válido: MOVIMIENTO, INCIDENTE o SIN_CAMBIO.");
        RuleFor(x => x.IncidentId)
            .NotNull().WithMessage("Indica el incidente levantado por el equipo no localizado.")
            .When(x => x.Adjustment == InventoryAdjustmentCodes.Incidente);
    }
}

public class CancelInventorySessionValidator : AbstractValidator<CancelInventorySessionCommand>
{
    public CancelInventorySessionValidator()
    {
        RuleFor(x => x.ExpectedVersion)
            .GreaterThan(0).WithMessage("Debe indicar la versión del conteo que está viendo (expectedVersion).");

        RuleFor(x => x.Reason)
            .Must(r => !string.IsNullOrWhiteSpace(r) && r.Trim().Length >= 5)
            .WithMessage("Explica por qué se cancela el conteo (al menos 5 caracteres).")
            .MaximumLength(500);
    }
}

public class CloseInventorySessionValidator : AbstractValidator<CloseInventorySessionCommand>
{
    public CloseInventorySessionValidator()
    {
        RuleFor(x => x.ExpectedVersion)
            .GreaterThan(0).WithMessage("Debe indicar la versión del conteo que está viendo (expectedVersion).");
    }
}

public class CreateInventorySessionValidator : AbstractValidator<CreateInventorySessionCommand>
{
    public CreateInventorySessionValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Ponle nombre al conteo.").MaximumLength(150);
        RuleFor(x => x.LocationId).GreaterThan(0).WithMessage("Elige qué edificio o área se va a contar.");
    }
}

public class GetInventorySessionByIdValidator : AbstractValidator<GetInventorySessionByIdQuery>
{
    public GetInventorySessionByIdValidator()
    {
        RuleFor(x => x.Status)
            .Must(s => InventoryRecordStatusCodes.DisplayOrder.Contains(s!)).WithMessage("Resultado no válido para filtrar el conteo.")
            .When(x => x.Status is not null);
    }
}

public class MarkInventoryRecordNotFoundValidator : AbstractValidator<MarkInventoryRecordNotFoundCommand>
{
    public MarkInventoryRecordNotFoundValidator()
    {
        RuleFor(x => x.ExpectedVersion)
            .GreaterThan(0).WithMessage("Debe indicar la versión del renglón que está viendo (expectedVersion).");
    }
}

public class ScanInventoryAssetValidator : AbstractValidator<ScanInventoryAssetCommand>
{
    public ScanInventoryAssetValidator()
    {
        RuleFor(x => x.InventoryCode).NotEmpty().WithMessage("Escanea o escribe el código de inventario.").MaximumLength(40);
        RuleFor(x => x.Notes).MaximumLength(1000).When(x => x.Notes is not null);
    }
}
