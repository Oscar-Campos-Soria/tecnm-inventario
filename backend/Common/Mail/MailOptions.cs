namespace TecnmInventario.Api.Common.Mail;

/// <summary>
/// SMTP de los avisos por correo (sección "Mail"; en producción las variables MAIL_* de .env.prod,
/// las escribe `tecnm mail setup`). Apagado por defecto: sin buzón no se encola nada.
/// Microsoft 365: smtp.office365.com, puerto 587 con STARTTLS; el buzón necesita SMTP AUTH habilitado.
/// </summary>
public sealed class MailOptions
{
    public const string SectionName = "Mail";

    public bool Enabled { get; set; }

    public string Host { get; set; } = "smtp.office365.com";

    public int Port { get; set; } = 587;

    public string User { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;

    /// <summary>Remitente; vacío = User.</summary>
    public string From { get; set; } = string.Empty;

    /// <summary>Buzón de la mesa de ayuda: recibe el aviso de cada ticket nuevo. Vacío = no se avisa.</summary>
    public string HelpdeskAddress { get; set; } = string.Empty;
}
