using TecnmCli.Tui;

namespace TecnmCli;

/// <summary>Una variable de .env.prod que se puede editar desde el menú. Key es la tecla.</summary>
internal sealed record EnvSetting(string Key, string Name, string Section, string Description, bool Secret = false);

/// <summary>
/// Editor de .env.prod (menú, opción V). Solo variables que basta con volver a crear los contenedores para aplicar
/// (o, las de respaldo, con volver a programar la tarea).
/// Quedan fuera las que romperían una instalación ya hecha: POSTGRES_* (la base conserva las suyas), JWT_SECRET,
/// OMNIROUTE_* (cifran las claves guardadas) y PUBLIC_HOST (va en el certificado y en las pantallas compiladas).
/// Los puertos tienen su propia opción porque reconstruyen las pantallas.
/// </summary>
internal static class EnvEditor
{
    public static readonly EnvSetting[] Settings =
    [
        new("1", "LOGINCONTROL_BASE_URL", "LoginControl", "URL https de LoginControl. Van las tres juntas, o las tres vacías."),
        new("2", "LOGINCONTROL_MODULE_ID", "LoginControl", "Id del módulo que entrega LoginControl."),
        new("3", "LOGINCONTROL_API_KEY", "LoginControl", "Clave del módulo. LoginControl la muestra una sola vez.", Secret: true),
        new("4", "ADMIN_EMAILS", "Acceso", "Correos que entran como administrador, separados por comas."),
        new("5", "ALLOWED_EMAIL_DOMAINS", "Acceso", "Dominios de correo permitidos, separados por comas y sin @."),
        new("6", "MAIL_ENABLED", "Correo", "Avisos de tickets por correo: true o false."),
        new("7", "MAIL_HOST", "Correo", "Servidor SMTP. Vacío = smtp.office365.com."),
        new("8", "MAIL_PORT", "Correo", "Puerto SMTP. Vacío = 587."),
        new("9", "MAIL_USER", "Correo", "Correo completo del buzón que envía."),
        new("A", "MAIL_PASSWORD", "Correo", "Contraseña del buzón.", Secret: true),
        new("B", "MAIL_FROM", "Correo", "Remitente. Vacío = el mismo buzón."),
        new("C", "MAIL_HELPDESK", "Correo", "Buzón que recibe cada ticket nuevo. Vacío = no avisar."),
        new("D", "IA_API_KEY", "Asistente IA", "Clave de OmniRoute para la API; la crea ai install.", Secret: true),
        new("E", "IA_MODEL", "Asistente IA", "Combo de modelos de OmniRoute. Vacío = tecnm-asistente."),
        new("F", "BACKUP_START", "Respaldos", "Hora del primer respaldo del día, HH:mm. Vacío = 02:00 (sin gente en el sistema)."),
        new("H", "BACKUP_EVERY_HOURS", "Respaldos", "Cada cuántas horas desde esa hora: 1, 2, 3, 4, 6, 8, 12 o 24. Vacío = 24."),
        new("I", "BACKUP_TYPE", "Respaldos", "completo (siempre todo) o diferencial (lo nuevo desde el último completo). Vacío = diferencial."),
        new("J", "BACKUP_FULL_DAY", "Respaldos", "Con diferencial, día del respaldo completo: lunes … domingo. Vacío = domingo."),
    ];

    /// <summary>Lo que impediría arrancar la API o entrar al sistema, solo de las secciones que cambiaron. Nunca incluye claves.</summary>
    public static IReadOnlyList<string> Problems(IReadOnlyDictionary<string, string> env, IEnumerable<string> changed)
    {
        var names = changed.ToList();
        var sections = Settings.Where(s => names.Contains(s.Name)).Select(s => s.Section).ToHashSet();
        string Value(string key) => env.GetValueOrDefault(key, "");
        var problems = new List<string>();

        var connecting = new[] { "LOGINCONTROL_BASE_URL", "LOGINCONTROL_MODULE_ID", "LOGINCONTROL_API_KEY" }.Any(k => Value(k).Length > 0);
        if (sections.Contains("LoginControl") && connecting)
        {
            problems.AddRange(ProdEnv.CentralLoginProblems(env));
            if (Value("LOGINCONTROL_MODULE_ID").Length > 0 && !Guid.TryParse(Value("LOGINCONTROL_MODULE_ID"), out _))
                problems.Add("LOGINCONTROL_MODULE_ID no es un id válido (formato xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx).");
        }
        // Con LoginControl conectado y el acceso incompleto, nadie podría entrar.
        if (sections.Contains("Acceso") || (sections.Contains("LoginControl") && connecting)) problems.AddRange(ProdEnv.AccessProblems(env));

        if (sections.Contains("Respaldos")) problems.AddRange(BackupSettings.Problems(env));

        if (sections.Contains("Correo"))
        {
            if (Value("MAIL_ENABLED") is not ("" or "true" or "false")) problems.Add("MAIL_ENABLED debe ser true o false.");
            if (Value("MAIL_PORT").Length > 0 && (!int.TryParse(Value("MAIL_PORT"), out var port) || port is < 1 or > 65535))
                problems.Add("MAIL_PORT debe ser un puerto entre 1 y 65535.");
            if (Value("MAIL_ENABLED") == "true")
            {
                if (!Value("MAIL_USER").Contains('@')) problems.Add("MAIL_USER debe ser el correo completo del buzón.");
                if (Value("MAIL_PASSWORD").Length == 0) problems.Add("Falta MAIL_PASSWORD.");
            }
        }
        return problems;
    }
}

internal sealed partial class Deployment
{
    /// <summary>Valor guardado de una variable; las secretas, solo si existen.</summary>
    public string EnvDisplay(EnvSetting setting)
    {
        var value = Env.GetValueOrDefault(setting.Name, "");
        return value.Length == 0 ? "(vacío)" : setting.Secret ? "(guardada, no se muestra)" : value;
    }

    public string EnvValue(string name) => Env.GetValueOrDefault(name, "");

    /// <summary>
    /// Guarda los cambios juntos y vuelve a crear los contenedores que los usan (restart no relee el archivo).
    /// Si la API no levanta ofrece volver a la configuración anterior. Quien llama ya confirmó.
    /// </summary>
    public bool SaveEnv(IReadOnlyDictionary<string, string> changes)
    {
        Ui.Title("Guardar configuración");
        RequireInstalled();
        var before = File.ReadAllText(EnvFile);
        var after = changes.Aggregate(before, (text, change) => ProdEnv.Set(text, change.Key, change.Value));
        var env = ProdEnv.Parse(after);
        var problems = ProdEnv.Problems(env).Concat(EnvEditor.Problems(env, changes.Keys)).ToList();
        if (problems.Count > 0) throw CliException.Usage(string.Join(" ", problems), "No se guardó nada.");

        Certificates.WriteSecret(EnvFile, after);
        Ui.Ok($"database/.env.prod actualizado: {string.Join(", ", changes.Keys)}.");

        // El respaldo no vive en los contenedores: basta con volver a programar la tarea.
        var backupChanged = changes.Keys.Any(BackupSettings.Keys.Contains);
        if (backupChanged)
        {
            try { ScheduleBackup(); }
            catch (CliException ex) { Ui.Warn($"{ex.Message} Prográmalo con la opción P."); }
            if (changes.Keys.All(BackupSettings.Keys.Contains)) return true;
        }
        if (Start()) return true;

        // Con Ctrl+C solo se dejó de esperar: la API puede estar arrancando bien.
        if (OperationScope.Token.IsCancellationRequested) return false;
        if (!Ui.Confirm("El sistema no levantó con estos cambios. ¿Volver a la configuración anterior?", danger: true)) return false;
        Certificates.WriteSecret(EnvFile, before);
        Ui.Warn("Se restauró la configuración anterior.");
        Start();
        return false;
    }
}
