using FluentValidation;
using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Common.Authorization;
using TecnmInventario.Api.Common.Domain;
using TecnmInventario.Api.Data;
using TecnmInventario.Api.Modules.Maintenance;

namespace TecnmInventario.Api.Modules.Maintenance;

public class CancelMaintenanceValidator : AbstractValidator<CancelMaintenanceCommand>
{
    public const int MaxReasonLength = 500;

    public CancelMaintenanceValidator()
    {
        RuleFor(x => x.ExpectedVersion)
            .GreaterThan(0).WithMessage("Debe indicar la versión del mantenimiento que está viendo (expectedVersion).");

        RuleFor(x => x.Reason)
            .Must(r => !string.IsNullOrWhiteSpace(r)).WithMessage("El motivo de la cancelación es obligatorio.")
            .Must(r => r is null || r.Trim().Length <= MaxReasonLength)
                .WithMessage($"El motivo no puede superar {MaxReasonLength} caracteres.");
    }
}

public class CompleteMaintenanceValidator : AbstractValidator<CompleteMaintenanceCommand>
{
    // numeric(14,2): 12 dígitos enteros y 2 decimales.
    private const decimal MaxCost = 999_999_999_999.99m;

    public CompleteMaintenanceValidator()
    {
        RuleFor(x => x.ExpectedVersion)
            .GreaterThan(0).WithMessage("Debe indicar la versión del mantenimiento que está viendo (expectedVersion).");

        RuleFor(x => x.Description)
            .MaximumLength(4000)
            .When(x => x.Description is not null);

        RuleFor(x => x.PartsUsed)
            .MaximumLength(4000)
            .When(x => x.PartsUsed is not null);

        RuleFor(x => x.Cost)
            .GreaterThanOrEqualTo(0).WithMessage("El costo no puede ser negativo.")
            .LessThanOrEqualTo(MaxCost).WithMessage("El costo excede el máximo permitido.")
            .PrecisionScale(14, 2, ignoreTrailingZeros: true)
                .WithMessage("El costo admite como máximo 2 decimales.")
            .When(x => x.Cost is not null);

        RuleFor(x => x.IncidentSolution)
            .NotEmpty().WithMessage("Escribe la solución del incidente para resolverlo junto con el mantenimiento.")
            .MaximumLength(4000)
            .When(x => x.ResolveIncident);

        RuleFor(x => x.NextMaintenanceAt)
            .Must(d => MaintenanceDates.ToUtc(d!.Value) > DateTime.UtcNow)
            .WithMessage("La fecha del próximo mantenimiento debe ser posterior a la actual.")
            .When(x => x.NextMaintenanceAt is not null);
    }
}

public class DeleteMaintenanceValidator : AbstractValidator<DeleteMaintenanceCommand>
{
    public DeleteMaintenanceValidator()
    {
        RuleFor(x => x.ExpectedVersion)
            .GreaterThan(0).WithMessage("Debe indicar la versión del mantenimiento que está viendo (expectedVersion).");
    }
}

public class GetMaintenanceScheduleValidator : AbstractValidator<GetMaintenanceScheduleQuery>
{
    public const int MinDays = 1;
    public const int MaxDays = 365;

    public GetMaintenanceScheduleValidator()
    {
        RuleFor(x => x.Days)
            .InclusiveBetween(MinDays, MaxDays)
            .WithMessage($"La ventana debe estar entre {MinDays} y {MaxDays} días.")
            .When(x => x.Days is not null);
    }
}

public class GetMaintenanceValidator : AbstractValidator<GetMaintenanceQuery>
{
    public GetMaintenanceValidator()
    {
        RuleForEach(x => x.Status)
            .Must(s => s is not null && MaintenanceStatusCodes.All.Contains(s.Trim().ToUpperInvariant()))
            .WithMessage("El estado de mantenimiento indicado no es válido. Valores: PROGRAMADO, EN_CURSO, COMPLETADO, CANCELADO.")
            .When(x => x.Status is not null);

        RuleFor(x => x.Search)
            .MaximumLength(200)
            .When(x => x.Search is not null);
    }
}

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
                // Solo esta regla: sin CurrentValidator la condición también apagaba el NotNull de arriba.
                .When(x => x.PerformedAt is not null, ApplyConditionTo.CurrentValidator);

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

public class ScheduleMaintenanceValidator : AbstractValidator<ScheduleMaintenanceCommand>
{
    private readonly TecnmInventarioDbContext _context;
    private readonly IRolePermissionService _rolePermissions;

    public ScheduleMaintenanceValidator(TecnmInventarioDbContext context, IRolePermissionService rolePermissions)
    {
        _context = context;
        _rolePermissions = rolePermissions;

        RuleFor(x => x.AssetId)
            .MustAsync(AssetExists).WithMessage("El activo especificado no existe.");

        RuleFor(x => x.AssetId)
            .MustAsync(AssetNotDisposed)
            .WithMessage("No se puede programar un mantenimiento sobre un activo dado de baja.");

        RuleFor(x => x.MaintenanceTypeId)
            .MustAsync(TypeExists).WithMessage("El tipo de mantenimiento especificado no existe.");

        RuleFor(x => x.ScheduledAt)
            .NotNull().WithMessage("La fecha programada es obligatoria.");

        RuleFor(x => x.PerformedBy)
            .MustAsync(async (id, ct) => await MaintenanceTechnicianRule.IsValidAsync(_context, _rolePermissions, id!.Value, ct))
            .WithMessage(MaintenanceTechnicianRule.InvalidMessage)
            .When(x => x.PerformedBy is not null);

        RuleFor(x => x.Description)
            .MaximumLength(4000)
            .When(x => x.Description is not null);
    }

    private async Task<bool> AssetExists(long id, CancellationToken ct)
        => await _context.Assets.AnyAsync(a => a.AssetId == id && !a.IsDeleted, ct);

    // Si el activo no existe no es este el mensaje que toca: lo da AssetExists.
    private async Task<bool> AssetNotDisposed(long id, CancellationToken ct)
        => !await _context.Assets.AnyAsync(
            a => a.AssetId == id && !a.IsDeleted && a.AssetStatus.Code == AssetStatusCodes.DadoDeBaja, ct);

    // MaintenanceType es un catálogo exento del filtro: !IsDeleted explícito.
    private async Task<bool> TypeExists(long id, CancellationToken ct)
        => await _context.MaintenanceTypes.AnyAsync(t => t.MaintenanceTypeId == id && !t.IsDeleted, ct);
}

// El estado del activo (DADO_DE_BAJA) NO se valida aquí: se decide en el handler,
// con el activo ya bloqueado (regla 19).
public class StartDirectMaintenanceValidator : AbstractValidator<StartDirectMaintenanceCommand>
{
    private readonly TecnmInventarioDbContext _context;
    private readonly IRolePermissionService _rolePermissions;

    public StartDirectMaintenanceValidator(TecnmInventarioDbContext context, IRolePermissionService rolePermissions)
    {
        _context = context;
        _rolePermissions = rolePermissions;

        RuleFor(x => x.AssetId)
            .MustAsync(AssetExists).WithMessage("El activo especificado no existe.");

        RuleFor(x => x.MaintenanceTypeId)
            .MustAsync(TypeExists).WithMessage("El tipo de mantenimiento especificado no existe.");

        RuleFor(x => x.PerformedBy)
            .MustAsync(async (id, ct) => await MaintenanceTechnicianRule.IsValidAsync(_context, _rolePermissions, id!.Value, ct))
            .WithMessage(MaintenanceTechnicianRule.InvalidMessage)
            .When(x => x.PerformedBy is not null);

        RuleFor(x => x.IncidentId)
            .GreaterThan(0).WithMessage("El incidente indicado no es válido.")
            .When(x => x.IncidentId is not null);

        RuleFor(x => x.Description)
            .MaximumLength(4000)
            .When(x => x.Description is not null);
    }

    private async Task<bool> AssetExists(long id, CancellationToken ct)
        => await _context.Assets.AnyAsync(a => a.AssetId == id && !a.IsDeleted, ct);

    private async Task<bool> TypeExists(long id, CancellationToken ct)
        => await _context.MaintenanceTypes.AnyAsync(t => t.MaintenanceTypeId == id && !t.IsDeleted, ct);
}

public class StartMaintenanceValidator : AbstractValidator<StartMaintenanceCommand>
{
    public StartMaintenanceValidator()
    {
        RuleFor(x => x.ExpectedVersion)
            .GreaterThan(0).WithMessage("Debe indicar la versión del mantenimiento que está viendo (expectedVersion).");

        RuleFor(x => x.IncidentId)
            .GreaterThan(0).WithMessage("El incidente indicado no es válido.")
            .When(x => x.IncidentId is not null);
    }
}

// Las comprobaciones que dependen del estado guardado (tipo existente, técnico válido)
// viven en el handler: solo se aplican cuando el valor realmente cambia, para que
// reenviar un valor sin cambios nunca falle.
public class UpdateMaintenanceValidator : AbstractValidator<UpdateMaintenanceCommand>
{
    public UpdateMaintenanceValidator()
    {
        RuleFor(x => x.ExpectedVersion)
            .GreaterThan(0).WithMessage("Debe indicar la versión del mantenimiento que está viendo (expectedVersion).");

        RuleFor(x => x.Description)
            .MaximumLength(4000)
            .When(x => x.Description is not null);
    }
}
