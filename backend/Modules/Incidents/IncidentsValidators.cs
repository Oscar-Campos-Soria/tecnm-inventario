using FluentValidation;
using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Common.Domain;
using TecnmInventario.Api.Data;
using TecnmInventario.Api.Modules.Incidents;

namespace TecnmInventario.Api.Modules.Incidents;

public class AssignIncidentValidator : AbstractValidator<AssignIncidentCommand>
{
    public AssignIncidentValidator()
    {
        RuleFor(x => x.ExpectedVersion)
            .GreaterThan(0).WithMessage("Debe indicar la versión del incidente que está viendo (expectedVersion).");

        RuleFor(x => x.AssignedToUserId)
            .GreaterThan(0).WithMessage("Debe indicar el técnico a asignar.");
    }
}

public class CreateIncidentValidator : AbstractValidator<CreateIncidentCommand>
{
    private readonly TecnmInventarioDbContext _context;

    public CreateIncidentValidator(TecnmInventarioDbContext context)
    {
        _context = context;

        RuleFor(x => x.AssetId)
            .MustAsync(AssetExists).WithMessage("El activo especificado no existe.");

        RuleFor(x => x.IncidentTypeId)
            .MustAsync(TypeExists).WithMessage("El tipo de incidente especificado no existe.");

        RuleFor(x => x.IncidentPriorityId)
            .MustAsync(PriorityExists).WithMessage("La prioridad especificada no existe.");

        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("El título es obligatorio.")
            .MaximumLength(200);

        RuleFor(x => x.Description)
            .MaximumLength(4000)
            .When(x => x.Description is not null);
    }

    private async Task<bool> AssetExists(long id, CancellationToken ct)
        => await _context.Assets.AnyAsync(a => a.AssetId == id && !a.IsDeleted, ct);

    private async Task<bool> TypeExists(long id, CancellationToken ct)
        => await _context.IncidentTypes.AnyAsync(t => t.IncidentTypeId == id && !t.IsDeleted, ct);

    private async Task<bool> PriorityExists(long id, CancellationToken ct)
        => await _context.IncidentPriorities.AnyAsync(p => p.IncidentPriorityId == id && !p.IsDeleted, ct);
}

public class DeleteIncidentValidator : AbstractValidator<DeleteIncidentCommand>
{
    public DeleteIncidentValidator()
    {
        RuleFor(x => x.ExpectedVersion)
            .GreaterThan(0).WithMessage("Debe indicar la versión del incidente que está viendo (expectedVersion).");
    }
}

public class GetIncidentsValidator : AbstractValidator<GetIncidentsQuery>
{
    private static readonly string[] ValidStatusCodes =
        IncidentStatusCodes.Open
            .Concat(new[] { IncidentStatusCodes.Resuelto, IncidentStatusCodes.Cerrado })
            .ToArray();

    private readonly TecnmInventarioDbContext _context;

    public GetIncidentsValidator(TecnmInventarioDbContext context)
    {
        _context = context;

        RuleFor(x => x.StatusCode)
            .Must(code => ValidStatusCodes.Contains(code!.Trim().ToUpperInvariant()))
            .WithMessage("El estado de incidente especificado no es válido.")
            .When(x => !string.IsNullOrWhiteSpace(x.StatusCode));

        RuleFor(x => x.PriorityCode)
            .MustAsync(PriorityExists).WithMessage("La prioridad especificada no existe.")
            .When(x => !string.IsNullOrWhiteSpace(x.PriorityCode));

        RuleFor(x => x.Search)
            .MaximumLength(100)
            .When(x => x.Search is not null);

        RuleFor(x => x.OnlyOpen)
            .Must(_ => false)
            .When(x => x.OnlyOpen == true && !string.IsNullOrWhiteSpace(x.StatusCode))
            .WithMessage("Use 'status' o 'onlyOpen', pero no ambos a la vez.");
    }

    private async Task<bool> PriorityExists(string? code, CancellationToken ct)
    {
        var normalized = code!.Trim().ToUpperInvariant();
        return await _context.IncidentPriorities
            .AnyAsync(p => p.Code == normalized && !p.IsDeleted, ct);
    }
}

public class ResolveIncidentValidator : AbstractValidator<ResolveIncidentCommand>
{
    public ResolveIncidentValidator()
    {
        RuleFor(x => x.ExpectedVersion)
            .GreaterThan(0).WithMessage("Debe indicar la versión del incidente que está viendo (expectedVersion).");

        RuleFor(x => x.Solution)
            .NotEmpty().WithMessage("La solución aplicada es obligatoria para resolver un incidente.")
            .MaximumLength(4000);

        RuleFor(x => x.Diagnosis)
            .MaximumLength(4000)
            .When(x => x.Diagnosis is not null);
    }
}

public class UpdateIncidentStatusValidator : AbstractValidator<UpdateIncidentStatusCommand>
{
    public UpdateIncidentStatusValidator()
    {
        RuleFor(x => x.ExpectedVersion)
            .GreaterThan(0).WithMessage("Debe indicar la versión del incidente que está viendo (expectedVersion).");

        RuleFor(x => x.NewStatusCode)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("El nuevo estado es obligatorio.")
            .Must(code => code != IncidentStatusCodes.Resuelto)
            .WithMessage("Para resolver un incidente use el endpoint de resolución (requiere la solución aplicada).")
            .Must(code => IncidentStatusTransitions.ManualTargets.Contains(code))
            .WithMessage("El estado indicado no es válido. Permitidos: EN_DIAGNOSTICO, EN_REPARACION, CERRADO.");

        RuleFor(x => x.Reason)
            .MaximumLength(500)
            .When(x => x.Reason is not null);
    }
}
