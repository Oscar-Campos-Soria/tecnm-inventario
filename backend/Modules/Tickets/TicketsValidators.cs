using FluentValidation;
using TecnmInventario.Api.Common.Domain;
using TecnmInventario.Api.Modules.Tickets;

namespace TecnmInventario.Api.Modules.Tickets;

public class AddTicketCommentValidator : AbstractValidator<AddTicketCommentCommand>
{
    public AddTicketCommentValidator()
    {
        RuleFor(x => x.Body)
            .NotEmpty().WithMessage("El comentario no puede estar vacío.")
            .MaximumLength(4000);
    }
}

public class AssignTicketValidator : AbstractValidator<AssignTicketCommand>
{
    public AssignTicketValidator()
    {
        RuleFor(x => x.ExpectedVersion)
            .GreaterThan(0).WithMessage("Debe indicar la versión del ticket que está viendo (expectedVersion).");

        RuleFor(x => x.AssignedToUserId)
            .GreaterThan(0).WithMessage("Debe indicar el técnico a asignar.");
    }
}

public class CreateTicketValidator : AbstractValidator<CreateTicketCommand>
{
    public CreateTicketValidator()
    {
        RuleFor(x => x.CategoryId)
            .GreaterThan(0).WithMessage("Debe indicar el tipo de ticket.");

        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("El título es obligatorio.")
            .MaximumLength(200)
            // Va al asunto de los avisos por correo: una sola línea.
            .Must(t => t is null || t.IndexOfAny(['\r', '\n']) < 0).WithMessage("El título debe ir en una sola línea.");

        RuleFor(x => x.Description)
            .MaximumLength(4000)
            .When(x => x.Description is not null);

        RuleFor(x => x.PriorityId).GreaterThan(0).When(x => x.PriorityId.HasValue);
        RuleFor(x => x.AssetId).GreaterThan(0).When(x => x.AssetId.HasValue);
        RuleFor(x => x.LocationId).GreaterThan(0).When(x => x.LocationId.HasValue);
    }
}

public class GetTicketStatsValidator : AbstractValidator<GetTicketStatsQuery>
{
    public GetTicketStatsValidator()
    {
        RuleFor(x => x.To).GreaterThan(x => x.From).WithMessage("La fecha final debe ser posterior a la inicial.");
        RuleFor(x => x).Must(x => x.To - x.From <= TimeSpan.FromDays(366))
            .WithMessage("El periodo no puede pasar de un año.");
    }
}

public class GetTicketsValidator : AbstractValidator<GetTicketsQuery>
{
    public GetTicketsValidator()
    {
        RuleFor(x => x.Status)
            .Must(code => TicketStatusCodes.All.Contains(code!.Trim().ToUpperInvariant()))
            .WithMessage("El estado de ticket especificado no es válido.")
            .When(x => !string.IsNullOrWhiteSpace(x.Status));

        RuleFor(x => x.Search)
            .MaximumLength(100)
            .When(x => x.Search is not null);

        RuleFor(x => x.OnlyOpen)
            .Must(_ => false)
            .When(x => x.OnlyOpen == true && !string.IsNullOrWhiteSpace(x.Status))
            .WithMessage("Use 'status' o 'onlyOpen', pero no ambos a la vez.");

        RuleFor(x => x.Unassigned)
            .Must(_ => false)
            .When(x => x.Unassigned == true && x.AssignedTo.HasValue)
            .WithMessage("Use 'assignedTo' o 'unassigned', pero no ambos a la vez.");
    }
}

public class LinkTicketIncidentValidator : AbstractValidator<LinkTicketIncidentCommand>
{
    public LinkTicketIncidentValidator()
    {
        RuleFor(x => x.ExpectedVersion)
            .GreaterThan(0).WithMessage("Debe indicar la versión del ticket que está viendo (expectedVersion).");

        RuleFor(x => x.IncidentId)
            .GreaterThan(0).WithMessage("Debe indicar el incidente a vincular.");
    }
}

public class ResolveTicketValidator : AbstractValidator<ResolveTicketCommand>
{
    public ResolveTicketValidator()
    {
        RuleFor(x => x.ExpectedVersion)
            .GreaterThan(0).WithMessage("Debe indicar la versión del ticket que está viendo (expectedVersion).");

        RuleFor(x => x.Resolution)
            .NotEmpty().WithMessage("Describa qué se hizo para resolver el ticket.")
            .MaximumLength(4000);
    }
}

public class UpdateTicketPriorityValidator : AbstractValidator<UpdateTicketPriorityCommand>
{
    public UpdateTicketPriorityValidator()
    {
        RuleFor(x => x.ExpectedVersion)
            .GreaterThan(0).WithMessage("Debe indicar la versión del ticket que está viendo (expectedVersion).");

        RuleFor(x => x.PriorityId)
            .GreaterThan(0).WithMessage("Debe indicar la prioridad.");
    }
}

public class UpdateTicketStatusValidator : AbstractValidator<UpdateTicketStatusCommand>
{
    public UpdateTicketStatusValidator()
    {
        RuleFor(x => x.ExpectedVersion)
            .GreaterThan(0).WithMessage("Debe indicar la versión del ticket que está viendo (expectedVersion).");

        RuleFor(x => x.NewStatus)
            .NotEmpty()
            .Must(code => code is not null
                && TicketStatusTransitions.ManualTargets.Contains(code.Trim().ToUpperInvariant()))
            .WithMessage("Estado destino no válido. Para resolver use el endpoint /resolve.");

        RuleFor(x => x.Reason)
            .MaximumLength(500)
            .When(x => x.Reason is not null);
    }
}
