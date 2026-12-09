using Microsoft.Extensions.Options;
using TecnmInventario.Api.Common.Text;
using TecnmInventario.Api.Core.Entities;
using TecnmInventario.Api.Data;

namespace TecnmInventario.Api.Common.Mail;

/// <summary>
/// Encola un correo en mail_outbox dentro de la transacción del comando que lo origina: si el comando
/// falla, el aviso no sale. Con el correo apagado o sin destinatario no hace nada.
/// </summary>
public sealed class MailQueue
{
    private readonly TecnmInventarioDbContext _context;
    private readonly MailOptions _options;

    public MailQueue(TecnmInventarioDbContext context, IOptions<MailOptions> options)
    {
        _context = context;
        _options = options.Value;
    }

    public bool Enabled => _options.Enabled;

    public async Task EnqueueAsync(string? to, string subject, string body, CancellationToken cancellationToken)
    {
        if (!_options.Enabled || string.IsNullOrWhiteSpace(to)) return;
        // El asunto sale de texto del usuario (título del ticket): CR/LF romperían MailMessage
        // (y serían inyección de cabeceras).
        subject = TextLines.SingleLine(subject);
        _context.Set<MailOutbox>().Add(new MailOutbox
        {
            ToAddress = to.Trim(),
            Subject = subject.Length > 200 ? subject[..200] : subject,
            Body = body,
            NextAttemptAt = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow
        });
        await _context.SaveChangesAsync(cancellationToken);
    }
}
