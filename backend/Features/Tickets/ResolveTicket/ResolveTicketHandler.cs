using Mediator;
using Microsoft.Extensions.Options;
using TecnmInventario.Api.Common.Audit;
using TecnmInventario.Api.Common.Domain;
using TecnmInventario.Api.Common.Errors;
using TecnmInventario.Api.Common.Security;
using TecnmInventario.Api.Data;
using TecnmInventario.Api.Features.Tickets.Shared;

namespace TecnmInventario.Api.Features.Tickets.ResolveTicket;

public sealed class ResolveTicketHandler : ICommandHandler<ResolveTicketCommand, ResolveTicketResponse>
{
    private readonly TecnmInventarioDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditLogService _auditLog;
    private readonly TicketOptions _options;
    private readonly TicketMail? _mail;

    public ResolveTicketHandler(
        TecnmInventarioDbContext context,
        ICurrentUserService currentUser,
        IAuditLogService auditLog,
        IOptions<TicketOptions> options,
        TicketMail? mail = null)
    {
        _context = context;
        _currentUser = currentUser;
        _auditLog = auditLog;
        _options = options.Value;
        _mail = mail;
    }

    public async ValueTask<ResolveTicketResponse> Handle(
        ResolveTicketCommand command, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();
        var ticket = await TicketAccess.GetVisibleAsync(_context, command.TicketId, userId, isManager: true, cancellationToken);

        if (!TicketStatusCodes.Open.Contains(ticket.Status))
            throw new BusinessRuleViolationException("Solo se puede resolver un ticket pendiente de atención.");

        var previous = new { ticket.Status, ticket.AssignedTo };
        var now = DateTime.UtcNow;

        _context.Entry(ticket).Property(t => t.Version).OriginalValue = command.ExpectedVersion;
        ticket.Status = TicketStatusCodes.Resuelto;
        ticket.Resolution = command.Resolution.Trim();
        ticket.ResolvedAt = now;
        ticket.UpdatedBy = userId;
        // Resuelto sin asignar (solución rápida): queda a nombre de quien lo resolvió.
        ticket.AssignedTo ??= userId;

        await _context.SaveChangesAsync(cancellationToken);
        await _context.Entry(ticket).ReloadAsync(cancellationToken);

        await _auditLog.LogAsync(
            tableName: "tickets",
            recordId: ticket.TicketId,
            action: "UPDATE",
            oldData: previous,
            newData: new { ticket.Status, ticket.AssignedTo, ticket.Resolution, ticket.ResolvedAt },
            cancellationToken);

        if (_mail is not null)
            await _mail.ToRequesterAsync(ticket, userId, "Tu ticket quedó resuelto",
                $"Solución: {ticket.Resolution}\n\nEntra a confirmar si quedó bien o a reabrirlo; si no respondes en {_options.AutoCloseDays} días se cierra solo.",
                cancellationToken);

        return new ResolveTicketResponse(
            ticket.TicketId, ticket.Status, now, now.AddDays(_options.AutoCloseDays), ticket.Version);
    }
}
