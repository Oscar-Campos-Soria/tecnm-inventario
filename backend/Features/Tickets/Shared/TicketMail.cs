using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TecnmInventario.Api.Common.Mail;
using TecnmInventario.Api.Common.Security;
using TecnmInventario.Api.Core.Entities;
using TecnmInventario.Api.Data;

namespace TecnmInventario.Api.Features.Tickets.Shared;

/// <summary>
/// Avisos de tickets por correo: al solicitante cuando algo espera de él o hay novedad, y a la mesa de
/// ayuda por cada ticket nuevo. No avisa a quien hizo el cambio. Correo apagado = no hace nada.
/// </summary>
public sealed class TicketMail
{
    private readonly TecnmInventarioDbContext _context;
    private readonly MailQueue _queue;
    private readonly MailOptions _mail;
    private readonly string _spaBaseUrl;

    public TicketMail(TecnmInventarioDbContext context, MailQueue queue, IOptions<MailOptions> mail, IOptions<AuthOptions> auth)
    {
        _context = context;
        _queue = queue;
        _mail = mail.Value;
        _spaBaseUrl = auth.Value.SpaBaseUrl.TrimEnd('/');
    }

    public static string Number(long ticketId) => $"TK-{ticketId:D6}";

    private string Link(Ticket ticket) => $"{_spaBaseUrl}/tickets/{ticket.TicketId}";

    /// <summary>Al solicitante, salvo que él mismo haya hecho el cambio.</summary>
    public async Task ToRequesterAsync(Ticket ticket, long actorId, string headline, string? detail, CancellationToken cancellationToken)
    {
        if (!_queue.Enabled || ticket.RequesterId == actorId) return;
        var email = await _context.AppUsers.Where(u => u.UserId == ticket.RequesterId).Select(u => u.Email).FirstOrDefaultAsync(cancellationToken);
        var body = $"{headline}\n\n{Number(ticket.TicketId)}: {ticket.Title}\n"
            + (string.IsNullOrWhiteSpace(detail) ? "" : $"\n{detail.Trim()}\n")
            + $"\nVer el ticket: {Link(ticket)}\n\nMesa de ayuda, TecNM. No respondas este correo: contesta desde el ticket.";
        await _queue.EnqueueAsync(email, $"{Number(ticket.TicketId)}: {headline}", body, cancellationToken);
    }

    /// <summary>A la mesa de ayuda (Mail:HelpdeskAddress), por cada ticket nuevo.</summary>
    public Task NewTicketAsync(Ticket ticket, string requesterName, CancellationToken cancellationToken) =>
        _queue.EnqueueAsync(
            _mail.HelpdeskAddress,
            $"{Number(ticket.TicketId)} nuevo: {ticket.Title}",
            $"{requesterName} levantó un ticket.\n\n{Number(ticket.TicketId)}: {ticket.Title}\n"
                + (string.IsNullOrWhiteSpace(ticket.Description) ? "" : $"\n{ticket.Description.Trim()}\n")
                + $"\nAsignarlo: {Link(ticket)}",
            cancellationToken);
}
