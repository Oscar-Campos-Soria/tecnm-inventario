using System.Net;
using System.Net.Mail;

namespace TecnmCli;

internal sealed partial class Deployment
{
    /// <summary>
    /// Pide el buzón SMTP y lo guarda en .env.prod (MAIL_*), enciende el correo y recrea la API.
    /// Microsoft 365: smtp.office365.com:587 con STARTTLS; TI debe habilitar SMTP AUTH en ese buzón.
    /// </summary>
    public bool MailSetup()
    {
        Ui.Title("Correo (avisos de tickets)");
        RequireInstalled();
        var env = Env;
        Ui.Info("Microsoft 365: servidor smtp.office365.com, puerto 587. El buzón necesita SMTP AUTH habilitado (lo hace TI en el centro de administración).");
        var host = Ui.Ask("Servidor SMTP", env.GetValueOrDefault("MAIL_HOST", "smtp.office365.com"));
        var port = Ui.Ask("Puerto", env.GetValueOrDefault("MAIL_PORT", "587"));
        if (!int.TryParse(port, out var portNumber) || portNumber is < 1 or > 65535) throw CliException.Usage($"Puerto inválido: {port}.");
        var user = Ui.Ask("Usuario (correo del buzón)", env.GetValueOrDefault("MAIL_USER"));
        if (!user.Contains('@')) throw CliException.Usage("El usuario debe ser el correo completo del buzón.");
        var password = Ui.Secret("Contraseña del buzón (Enter = conservar la actual)");
        if (password.Length == 0) password = env.GetValueOrDefault("MAIL_PASSWORD", "");
        if (password.Length == 0) throw CliException.Usage("Falta la contraseña del buzón.");
        var helpdesk = Ui.Ask("Buzón de la mesa de ayuda (recibe cada ticket nuevo; vacío = no avisar)", env.GetValueOrDefault("MAIL_HELPDESK", ""));

        var text = File.ReadAllText(EnvFile);
        foreach (var (key, value) in new[]
                 {
                     ("MAIL_ENABLED", "true"), ("MAIL_HOST", host), ("MAIL_PORT", portNumber.ToString()), ("MAIL_USER", user),
                     ("MAIL_PASSWORD", password), ("MAIL_FROM", user), ("MAIL_HELPDESK", helpdesk),
                 })
            text = ProdEnv.Set(text, key, value);
        Certificates.WriteSecret(EnvFile, text);
        Ui.Ok("Correo guardado en database/.env.prod (la contraseña no se muestra).");
        Ui.Info($"Pruébalo antes de esperar avisos: tecnm mail test {user}");
        if (Shell.Capture("docker", Compose("up", "-d", "api")).Code != 0) Ui.Warn("No se pudo recrear la API: reinícala con tecnm restart.");
        return true;
    }

    /// <summary>Manda un correo de prueba con lo que hay en .env.prod (no pasa por la API ni por la bandeja).</summary>
    public bool MailTest(string to)
    {
        Ui.Title("Prueba de correo");
        RequireInstalled();
        var env = Env;
        if (string.IsNullOrEmpty(env.GetValueOrDefault("MAIL_USER"))) { Ui.Error("No hay buzón configurado: corre tecnm mail setup."); return false; }
        try
        {
            using var client = new SmtpClient(env.GetValueOrDefault("MAIL_HOST", "smtp.office365.com"), int.Parse(env.GetValueOrDefault("MAIL_PORT", "587")))
            {
                EnableSsl = true,
                Credentials = new NetworkCredential(env["MAIL_USER"], env.GetValueOrDefault("MAIL_PASSWORD", "")),
                Timeout = 30_000,
            };
            using var message = new MailMessage(env.GetValueOrDefault("MAIL_FROM", env["MAIL_USER"]), to,
                "Prueba del inventario TecNM", "Si lees esto, los avisos de tickets por correo ya funcionan.");
            client.Send(message);
            Ui.Ok($"Enviado a {to}. Revisa la bandeja (y el correo no deseado).");
            return true;
        }
        catch (Exception ex) when (ex is SmtpException or FormatException or InvalidOperationException)
        {
            Ui.Error($"No salió: {ex.Message} {ex.InnerException?.Message}");
            Ui.Info("En Microsoft 365, \"5.7.139 Authentication unsuccessful\" o \"SmtpClientAuthentication is disabled\" = TI debe habilitar SMTP AUTH en el buzón (o la cuenta tiene MFA sin contraseña de aplicación).");
            return false;
        }
    }

    /// <summary>Apaga los avisos (MAIL_ENABLED=false); el buzón queda guardado.</summary>
    public bool MailDisable()
    {
        Ui.Title("Apagar correo");
        RequireInstalled();
        Certificates.WriteSecret(EnvFile, ProdEnv.Set(File.ReadAllText(EnvFile), "MAIL_ENABLED", "false"));
        if (Shell.Capture("docker", Compose("up", "-d", "api")).Code != 0) Ui.Warn("No se pudo recrear la API: reinícala con tecnm restart.");
        Ui.Ok("Correo apagado. tecnm mail setup lo vuelve a encender.");
        return true;
    }
}
