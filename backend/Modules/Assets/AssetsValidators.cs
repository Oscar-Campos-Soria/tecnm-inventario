using FluentValidation;
using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Common.Domain;
using TecnmInventario.Api.Data;

namespace TecnmInventario.Api.Modules.Assets;

public class CreateAssetAssignmentValidator : AbstractValidator<CreateAssetAssignmentCommand>
{
    private readonly TecnmInventarioDbContext _context;

    public CreateAssetAssignmentValidator(TecnmInventarioDbContext context)
    {
        _context = context;

        RuleFor(x => x.AssetId)
            .MustAsync(AssetExists).WithMessage("El activo especificado no existe.");

        RuleFor(x => x.AssignedTo)
            .MustAsync(UserExists)
            .WithMessage("El usuario asignado no existe o está inactivo.");

        RuleFor(x => x.AssignmentTypeId)
            .MustAsync(AssignmentTypeExists)
            .WithMessage("El tipo de asignación no existe.");

        RuleFor(x => x.LocationId)
            .MustAsync(LocationExists).WithMessage("La ubicación especificada no existe.")
            .When(x => x.LocationId.HasValue);

        RuleFor(x => x.ExpectedVersion)
            .GreaterThan(0).WithMessage("Debe indicar la versión del activo que está viendo (expectedVersion).");
    }

    private async Task<bool> AssetExists(long id, CancellationToken ct)
        => await _context.Assets.AnyAsync(a => a.AssetId == id && !a.IsDeleted, ct);

    private async Task<bool> UserExists(long id, CancellationToken ct)
        => await _context.AppUsers
            .AnyAsync(u => u.UserId == id && !u.IsDeleted && u.Status == "activo", ct);

    private async Task<bool> AssignmentTypeExists(long id, CancellationToken ct)
        => await _context.AssignmentTypes
            .AnyAsync(t => t.AssignmentTypeId == id && !t.IsDeleted, ct);

    private async Task<bool> LocationExists(long? id, CancellationToken ct)
        => await _context.Locations
            .AnyAsync(l => l.LocationId == id && !l.IsDeleted, ct);
}

public class EndAssetAssignmentValidator : AbstractValidator<EndAssetAssignmentCommand>
{
    public EndAssetAssignmentValidator()
    {
        RuleFor(x => x.ExpectedVersion)
            .GreaterThan(0).WithMessage("Debe indicar la versión del activo que está viendo (expectedVersion).");
    }
}

public class CreateAssetValidator : AbstractValidator<CreateAssetCommand>
{
    private readonly TecnmInventarioDbContext _context;

    public CreateAssetValidator(TecnmInventarioDbContext context)
    {
        _context = context;

        RuleFor(x => x.InventoryCode)
            .NotEmpty().WithMessage("El código de inventario es obligatorio.")
            .MaximumLength(DbFieldLengths.Assets.InventoryCode)
            .MustAsync(BeUniqueInventoryCode).WithMessage("Ese código de inventario ya está en uso.");

        RuleFor(x => x.AssetTypeId)
            .MustAsync(AssetTypeExists).WithMessage("El tipo de activo especificado no existe.");

        RuleFor(x => x.ManufacturerId)
            .MustAsync(ManufacturerExists).WithMessage("El fabricante especificado no existe.")
            .When(x => x.ManufacturerId.HasValue);

        RuleFor(x => x.ModelId)
            .MustAsync(ModelExists).WithMessage("El modelo especificado no existe.")
            .When(x => x.ModelId.HasValue);

        RuleFor(x => x.CurrentLocationId)
            .MustAsync(LocationExists).WithMessage("La ubicación especificada no existe.")
            .When(x => x.CurrentLocationId.HasValue);
    }

    private async Task<bool> BeUniqueInventoryCode(string code, CancellationToken ct)
        => !await _context.Assets.AnyAsync(a => a.InventoryCode == code, ct);

    private async Task<bool> AssetTypeExists(long id, CancellationToken ct)
        => await _context.AssetTypes.AnyAsync(t => t.AssetTypeId == id && !t.IsDeleted, ct);

    private async Task<bool> ManufacturerExists(long? id, CancellationToken ct)
        => await _context.Manufacturers.AnyAsync(m => m.ManufacturerId == id && !m.IsDeleted, ct);

    private async Task<bool> ModelExists(long? id, CancellationToken ct)
        => await _context.Models.AnyAsync(m => m.ModelId == id && !m.IsDeleted, ct);

    private async Task<bool> LocationExists(long? id, CancellationToken ct)
        => await _context.Locations.AnyAsync(l => l.LocationId == id && !l.IsDeleted, ct);
}

public class GetAssetLabelsValidator : AbstractValidator<GetAssetLabelsQuery>
{
    public const int MaxLabels = 90;

    public GetAssetLabelsValidator()
    {
        RuleFor(x => x.AssetIds)
            .NotEmpty().WithMessage("Elige al menos un activo para imprimir su etiqueta.")
            .Must(ids => ids.Count <= MaxLabels).WithMessage($"Imprime a lo más {MaxLabels} etiquetas a la vez (tres hojas).");
    }
}

public class GetAssetsValidator : AbstractValidator<GetAssetsQuery>
{
    private static readonly string[] ValidStatusCodes =
    {
        AssetStatusCodes.Disponible, AssetStatusCodes.Asignado, AssetStatusCodes.EnMantenimiento,
        AssetStatusCodes.ConFalla, AssetStatusCodes.DadoDeBaja
    };

    public GetAssetsValidator()
    {
        RuleFor(x => x.Search).MaximumLength(100).When(x => x.Search is not null);

        RuleFor(x => x.StatusCode)
            .Must(code => ValidStatusCodes.Contains(code!.Trim().ToUpperInvariant()))
            .WithMessage("El estado de activo especificado no es válido.")
            .When(x => !string.IsNullOrWhiteSpace(x.StatusCode));
    }
}

public class CreateAssetMovementValidator : AbstractValidator<CreateAssetMovementCommand>
{
    private readonly TecnmInventarioDbContext _context;

    public CreateAssetMovementValidator(TecnmInventarioDbContext context)
    {
        _context = context;

        RuleFor(x => x.AssetId)
            .MustAsync(AssetExists).WithMessage("El activo especificado no existe.");

        RuleFor(x => x.ToLocationId)
            .MustAsync(LocationExists).WithMessage("La ubicación de destino no existe.");

        RuleFor(x => x.MovementReasonId)
            .MustAsync(ReasonExists).WithMessage("El motivo de movimiento no existe.");

        RuleFor(x => x.ExpectedVersion)
            .GreaterThan(0).WithMessage("Debe indicar la versión del activo que está viendo (expectedVersion).");
    }

    private async Task<bool> AssetExists(long id, CancellationToken ct)
        => await _context.Assets.AnyAsync(a => a.AssetId == id && !a.IsDeleted, ct);

    private async Task<bool> LocationExists(long id, CancellationToken ct)
        => await _context.Locations.AnyAsync(l => l.LocationId == id && !l.IsDeleted, ct);

    private async Task<bool> ReasonExists(long id, CancellationToken ct)
        => await _context.MovementReasons.AnyAsync(r => r.MovementReasonId == id && !r.IsDeleted, ct);
}

public class UpdateAssetStatusValidator : AbstractValidator<UpdateAssetStatusCommand>
{
    // DADO_DE_BAJA no se alcanza por aquí: exige la baja formal (POST /api/disposals,
    // con folio, motivo y precondiciones) para que no haya bajas sin acta.
    private static readonly HashSet<string> ValidCodes = new()
    {
        AssetStatusCodes.Disponible, AssetStatusCodes.Asignado, AssetStatusCodes.EnMantenimiento,
        AssetStatusCodes.ConFalla
    };

    private readonly TecnmInventarioDbContext _context;

    public UpdateAssetStatusValidator(TecnmInventarioDbContext context)
    {
        _context = context;

        RuleFor(x => x.NewStatusCode)
            .Must(code => code != AssetStatusCodes.DadoDeBaja)
            .WithMessage("Para dar de baja un activo use la baja formal (folio, motivo y acta).")
            .Must(code => code == AssetStatusCodes.DadoDeBaja || ValidCodes.Contains(code))
            .WithMessage($"Estado inválido. Valores permitidos: {string.Join(", ", ValidCodes)}.");

        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Debe indicar el motivo del cambio de estado.")
            .MaximumLength(500);

        RuleFor(x => x)
            .MustAsync(BeAValidTransition)
            .WithMessage("Esa transición de estado no está permitida.")
            .WithName("NewStatusCode")
            .When(x => ValidCodes.Contains(x.NewStatusCode));
    }

    private async Task<bool> BeAValidTransition(UpdateAssetStatusCommand command, CancellationToken ct)
    {
        var currentCode = await _context.Assets
            .Where(a => a.AssetId == command.AssetId && !a.IsDeleted)
            .Select(a => a.AssetStatus.Code)
            .FirstOrDefaultAsync(ct);

        // Si el activo no existe, no es responsabilidad del validator decirlo
        // (el Handler lanza 404); aquí solo evitamos un falso "transición
        // inválida" cuando en realidad el problema es otro.
        if (currentCode is null)
        {
            return true;
        }

        return AssetStatusTransitions.IsAllowed(currentCode, command.NewStatusCode);
    }
}

public class UpdateAssetValidator : AbstractValidator<UpdateAssetCommand>
{
    private readonly TecnmInventarioDbContext _context;

    public UpdateAssetValidator(TecnmInventarioDbContext context)
    {
        _context = context;

        RuleFor(x => x.ExpectedVersion)
            .GreaterThan(0)
            .WithMessage("Debe indicar la versión del activo que está editando.");

        RuleFor(x => x.ManufacturerId)
            .MustAsync(ManufacturerExists).WithMessage("El fabricante especificado no existe.")
            .When(x => x.ManufacturerId.HasValue);

        RuleFor(x => x.ModelId)
            .MustAsync(ModelExists).WithMessage("El modelo especificado no existe.")
            .When(x => x.ModelId.HasValue);

        RuleFor(x => x.SerialNumber).MaximumLength(DbFieldLengths.Assets.SerialNumber);
        RuleFor(x => x.Hostname).MaximumLength(DbFieldLengths.Assets.Hostname);
    }

    private async Task<bool> ManufacturerExists(long? id, CancellationToken ct)
        => await _context.Manufacturers.AnyAsync(m => m.ManufacturerId == id && !m.IsDeleted, ct);

    private async Task<bool> ModelExists(long? id, CancellationToken ct)
        => await _context.Models.AnyAsync(m => m.ModelId == id && !m.IsDeleted, ct);
}
