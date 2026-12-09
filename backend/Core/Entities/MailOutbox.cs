namespace TecnmInventario.Api.Core.Entities;

/// <summary>
/// Correo pendiente o enviado (tabla mail_outbox, scripts/add-mail-outbox.sql). Lo manda MailOutboxSender.
/// Mapeo manual en TecnmInventarioDbContext.Custom.cs.
/// </summary>
public partial class MailOutbox
{
    public long MailOutboxId { get; set; }

    public string ToAddress { get; set; } = null!;

    public string Subject { get; set; } = null!;

    public string Body { get; set; } = null!;

    public int Attempts { get; set; }

    public DateTime NextAttemptAt { get; set; }

    public DateTime? SentAt { get; set; }

    public string? LastError { get; set; }

    public DateTime CreatedAt { get; set; }
}
