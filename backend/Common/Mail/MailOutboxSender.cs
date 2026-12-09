using System.Net;
using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TecnmInventario.Api.Core.Entities;
using TecnmInventario.Api.Data;

namespace TecnmInventario.Api.Common.Mail;

/// <summary>
/// Cada minuto manda los correos pendientes de mail_outbox por SMTP (System.Net.Mail, sin librerías extra).
/// Un fallo reintenta con espera creciente (1, 4, 9… minutos) hasta MaxAttempts; luego queda con last_error.
/// </summary>
public sealed class MailOutboxSender : BackgroundService
{
    public const int MaxAttempts = 6;
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptions<MailOptions> _options;
    private readonly ILogger<MailOutboxSender> _logger;

    public MailOutboxSender(IServiceScopeFactory scopeFactory, IOptions<MailOptions> options, ILogger<MailOutboxSender> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Value.Enabled) return;
        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                await SendPendingAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Falló la pasada de envío de correo.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task SendPendingAsync(CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TecnmInventarioDbContext>();
        var now = DateTime.UtcNow;
        var pending = await context.Set<MailOutbox>()
            .Where(m => m.SentAt == null && m.Attempts < MaxAttempts && m.NextAttemptAt <= now)
            .OrderBy(m => m.MailOutboxId)
            .Take(50)
            .ToListAsync(cancellationToken);
        if (pending.Count == 0) return;

        using var client = CreateClient(_options.Value);
        foreach (var mail in pending)
        {
            try
            {
                using var message = CreateMessage(_options.Value, mail.ToAddress, mail.Subject, mail.Body);
                await client.SendMailAsync(message, cancellationToken);
                mail.SentAt = DateTime.UtcNow;
                mail.LastError = null;
            }
            catch (Exception ex) when (ex is SmtpException or InvalidOperationException or FormatException)
            {
                mail.Attempts++;
                mail.NextAttemptAt = DateTime.UtcNow.AddMinutes(mail.Attempts * mail.Attempts);
                // "Failure sending mail." no dice nada: la causa real (conexión, autenticación) viene en la interna.
                var error = ex.InnerException is null ? ex.Message : $"{ex.Message} {ex.InnerException.Message}";
                mail.LastError = error.Length > 500 ? error[..500] : error;
                _logger.LogWarning("Correo {Id} a {To} no salió (intento {N}): {Error}", mail.MailOutboxId, mail.ToAddress, mail.Attempts, mail.LastError);
            }
            await context.SaveChangesAsync(cancellationToken);
        }
    }

    public static SmtpClient CreateClient(MailOptions options) => new(options.Host, options.Port)
    {
        // 587 = STARTTLS (Microsoft 365); EnableSsl lo negocia. Nunca se manda la contraseña sin cifrar.
        EnableSsl = true,
        Credentials = new NetworkCredential(options.User, options.Password),
        DeliveryMethod = SmtpDeliveryMethod.Network,
        Timeout = 30_000
    };

    public static MailMessage CreateMessage(MailOptions options, string to, string subject, string body) =>
        new(string.IsNullOrWhiteSpace(options.From) ? options.User : options.From, to, subject, body)
        {
            BodyEncoding = System.Text.Encoding.UTF8,
            SubjectEncoding = System.Text.Encoding.UTF8,
            IsBodyHtml = false
        };
}
