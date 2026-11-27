using FluentValidation;
using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Common.Authorization;
using TecnmInventario.Api.Data;
using TecnmInventario.Api.Features.Maintenance.Shared;

namespace TecnmInventario.Api.Features.Maintenance.RecordMaintenance;

// El estado del activo (borrado, DADO_DE_BAJA) NO se valida aquí: se decide en el
// handler con el activo ya bloqueado (regla 19). Aquí solo forma y catálogos.
public class RecordMaintenanceValidator : AbstractValidator<RecordMaintenanceCommand>
{
    private const decimal MaxCost = 999_999_999_999.99m;

    // Holgura para relojes de cliente ligeramente adelantados.
    private static readonly TimeSpan ClockSkew = TimeSpan.FromMinutes(2);

    private readonly TecnmInventarioDbContext _context;
    private readonly IRolePermissionService _rolePermissions;

    public RecordMaintenanceValidator(TecnmInventarioDbContext context, IRolePermissionService rolePermissions)
    {
        _context = context;
        _rolePermissions = rolePermissions;

        RuleFor(x => x.AssetId)
            .MustAsync(AssetExists).WithMessage("El activo especificado no existe.");

        RuleFor(x => x.MaintenanceTypeId)
            .MustAsync(TypeExists).WithMessage("El tipo de mantenimiento especificado no existe.");

        RuleFor(x => x.PerformedAt)
            .NotNull().WithMessage("La fecha de realización es obligatoria.")
            .Must(d => MaintenanceDates.ToUtc(d!.Value) <= DateTime.UtcNow.Add(ClockSkew))
                .WithMessage("La fecha de realización no puede ser futura.")
                .When(x => x.PerformedAt is not null);

        RuleFor(x => x.StartedAt)
            .Must((command, started) => MaintenanceDates.ToUtc(started!.Value) <= MaintenanceDates.ToUtc(command.PerformedAt!.Value))
            .WithMessage("El inicio no puede ser posterior a la fecha de realización.")
            .When(x => x.StartedAt is not null && x.PerformedAt is not null);

        RuleFor(x => x.NextMaintenanceAt)
            .Must((command, next) => MaintenanceDates.ToUtc(next!.Value) > MaintenanceDates.ToUtc(command.PerformedAt!.Value))
            .WithMessage("La fecha del próximo mantenimiento debe ser posterior a la de realización.")
            .When(x => x.NextMaintenanceAt is not null && x.PerformedAt is not null);

        RuleFor(x => x.Description)
            .Must(d => !string.IsNullOrWhiteSpace(d)).WithMessage("Describe qué se hizo en el mantenimiento.")
            .MaximumLength(4000);

        RuleFor(x => x.PartsUsed)
            .MaximumLength(4000)
            .When(x => x.PartsUsed is not null);

        RuleFor(x => x.Cost)
            .GreaterThanOrEqualTo(0).WithMessage("El costo no puede ser negativo.")
            .LessThanOrEqualTo(MaxCost).WithMessage("El costo excede el máximo permitido.")
            .PrecisionScale(14, 2, ignoreTrailingZeros: true)
                .WithMessage("El costo admite como máximo 2 decimales.")
            .When(x => x.Cost is not null);

        RuleFor(x => x.PerformedBy)
            .MustAsync(async (id, ct) => await MaintenanceTechnicianRule.IsValidAsync(_context, _rolePermissions, id!.Value, ct))
            .WithMessage(MaintenanceTechnicianRule.InvalidMessage)
            .When(x => x.PerformedBy is not null);

        RuleFor(x => x.IncidentId)
            .GreaterThan(0).WithMessage("El incidente indicado no es válido.")
            .When(x => x.IncidentId is not null);
    }

    // Incluye los borrados lógicamente: el handler responde con el mensaje específico.
    private async Task<bool> AssetExists(long id, CancellationToken ct)
        => await _context.Assets.IgnoreQueryFilters(["SoftDelete"]).AnyAsync(a => a.AssetId == id, ct);

    private async Task<bool> TypeExists(long id, CancellationToken ct)
        => await _context.MaintenanceTypes.AnyAsync(t => t.MaintenanceTypeId == id && !t.IsDeleted, ct);
}
