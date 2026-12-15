using System.Globalization;
using System.Net;
using System.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;

namespace TecnmCli;

/// <summary>Orden de los scripts SQL de producción, leído de scripts/README.md.</summary>
internal static class SqlScripts
{
    private static readonly Regex ScriptPath = new(@"-f\s+(\S+\.sql)", RegexOptions.Compiled);

    /// <summary>
    /// Rutas relativas a la raíz del repo, en el orden del README. Se omiten los
    /// marcados como "OPCIONAL"/"solo desarrollo" y los que piden variables (-v).
    /// </summary>
    public static IReadOnlyList<string> ProductionOrder(string readme)
    {
        var result = new List<string>();
        foreach (var raw in readme.Split('\n'))
        {
            var line = raw.Trim();
            if (!line.StartsWith("psql", StringComparison.Ordinal)) continue;
            if (line.Contains("OPCIONAL", StringComparison.OrdinalIgnoreCase)
                || line.Contains("solo desarrollo", StringComparison.OrdinalIgnoreCase)
                || line.Contains(" -v ", StringComparison.Ordinal))
                continue;

            var match = ScriptPath.Match(line);
            if (!match.Success) continue;
            var path = match.Groups[1].Value;
            result.Add(path.StartsWith("../", StringComparison.Ordinal) ? path[3..] : $"scripts/{path}");
        }
        return result;
    }
}

/// <summary>
/// Nombres y retención de respaldos. Cada fecha tiene su base de datos completa (pg_dump) y, de documentos, un .tar.gz
/// completo o un diferencial con lo nuevo desde el último completo (su base, que va en el nombre).
/// </summary>
internal static class BackupFiles
{
    public const int Keep = 14;
    public const string DbPrefix = "tecnm-db-";
    public const string DocsPrefix = "tecnm-docs-";
    public const string DiffPrefix = "tecnm-docsdif-";
    public const string DbExtension = ".dump";
    public const string DocsExtension = ".tar.gz";
    private const string StampFormat = "yyyyMMdd-HHmmss";
    private const string DiffSeparator = "-desde-";

    public static string Stamp(DateTime now) => now.ToString(StampFormat, CultureInfo.InvariantCulture);
    public static DateTime? ParseStamp(string? stamp) =>
        DateTime.TryParseExact(stamp, StampFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;
    public static string DbFile(string stamp) => DbPrefix + stamp + DbExtension;
    public static string DocsFile(string stamp) => DocsPrefix + stamp + DocsExtension;
    public static string DiffFile(string stamp, string baseStamp) => DiffPrefix + stamp + DiffSeparator + baseStamp + DocsExtension;

    /// <summary>Fechas de respaldo con base de datos presente, de la más nueva a la más vieja.</summary>
    public static IReadOnlyList<string> Stamps(IEnumerable<string> fileNames) => fileNames
        .Where(f => f.StartsWith(DbPrefix, StringComparison.Ordinal) && f.EndsWith(DbExtension, StringComparison.Ordinal))
        .Select(f => f[DbPrefix.Length..^DbExtension.Length])
        .Where(s => ParseStamp(s) is not null)
        .OrderByDescending(s => s, StringComparer.Ordinal)
        .ToList();

    /// <summary>(fecha, base) de un diferencial de documentos; null si el nombre no lo es.</summary>
    public static (string Stamp, string Base)? ParseDiff(string fileName)
    {
        if (!fileName.StartsWith(DiffPrefix, StringComparison.Ordinal) || !fileName.EndsWith(DocsExtension, StringComparison.Ordinal)) return null;
        var parts = fileName[DiffPrefix.Length..^DocsExtension.Length].Split(DiffSeparator);
        return parts.Length == 2 && ParseStamp(parts[0]) is not null && ParseStamp(parts[1]) is not null ? (parts[0], parts[1]) : null;
    }

    /// <summary>Base del diferencial de esa fecha, o null si esa fecha no tiene diferencial.</summary>
    public static string? DiffBase(IEnumerable<string> fileNames, string stamp) =>
        fileNames.Select(ParseDiff).FirstOrDefault(d => d?.Stamp == stamp)?.Base;

    /// <summary>El respaldo completo de documentos más nuevo: la base de los diferenciales que siguen.</summary>
    public static string? LastFull(IEnumerable<string> fileNames)
    {
        var names = fileNames.ToHashSet();
        return Stamps(names).FirstOrDefault(s => names.Contains(DocsFile(s)));
    }

    /// <summary>
    /// Archivos que sobran al conservar los <see cref="Keep"/> respaldos más nuevos (y <paramref name="protect"/>, el que se
    /// va a restaurar). Nunca borra el completo del que depende un diferencial que se conserva.
    /// </summary>
    public static IReadOnlyList<string> ToDelete(IEnumerable<string> fileNames, string? protect = null)
    {
        var names = fileNames.ToList();
        var keep = Stamps(names).Take(Keep).ToHashSet();
        if (protect is not null) keep.Add(protect);
        foreach (var diff in names.Select(ParseDiff).OfType<(string Stamp, string Base)>())
            if (keep.Contains(diff.Stamp)) keep.Add(diff.Base);
        string? StampOf(string f) =>
            ParseDiff(f)?.Stamp
            ?? (f.StartsWith(DbPrefix, StringComparison.Ordinal) && f.EndsWith(DbExtension, StringComparison.Ordinal) ? f[DbPrefix.Length..^DbExtension.Length]
            : f.StartsWith(DocsPrefix, StringComparison.Ordinal) && f.EndsWith(DocsExtension, StringComparison.Ordinal) ? f[DocsPrefix.Length..^DocsExtension.Length]
            : null);
        return names.Where(f => StampOf(f) is { } s && ParseStamp(s) is not null && !keep.Contains(s)).ToList();
    }
}

internal enum BackupKind { Completo, Diferencial }

/// <summary>
/// Cuándo y cómo se respalda, desde .env.prod: BACKUP_START (HH:mm, la primera del día), BACKUP_EVERY_HOURS (divisor de 24),
/// BACKUP_TYPE (completo | diferencial) y BACKUP_FULL_DAY (con diferencial, el día del completo). Vacías = 02:00 cada 24 h,
/// diferencial con el completo el domingo. Con varios sistemas en un servidor, cada uno a otra hora: el pico es de disco.
/// </summary>
internal sealed record BackupSettings(TimeOnly Start, int EveryHours, BackupKind Type, DayOfWeek FullDay)
{
    public static readonly BackupSettings Default = new(new TimeOnly(2, 0), 24, BackupKind.Diferencial, DayOfWeek.Sunday);
    public static readonly string[] Keys = ["BACKUP_START", "BACKUP_EVERY_HOURS", "BACKUP_TYPE", "BACKUP_FULL_DAY"];
    public static readonly int[] ValidHours = [1, 2, 3, 4, 6, 8, 12, 24];

    private static readonly string[] DayNames = ["domingo", "lunes", "martes", "miercoles", "jueves", "viernes", "sabado"];

    private static string Plain(string value) => value.Trim().ToLowerInvariant().Replace('é', 'e').Replace('á', 'a');
    private static string? Value(IReadOnlyDictionary<string, string> env, string key) =>
        env.GetValueOrDefault(key) is { Length: > 0 } v && v.Trim().Length > 0 ? v.Trim() : null;

    private static TimeOnly? ParseStart(string? v) =>
        TimeOnly.TryParseExact(v, ["H:mm", "HH:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t : null;
    private static int? ParseHours(string? v) => int.TryParse(v, out var h) && ValidHours.Contains(h) ? h : null;
    private static BackupKind? ParseType(string? v) => v is null ? null : Plain(v) switch
    {
        "completo" => BackupKind.Completo, "diferencial" => BackupKind.Diferencial, _ => null,
    };
    private static DayOfWeek? ParseDay(string? v)
    {
        var i = v is null ? -1 : Array.IndexOf(DayNames, Plain(v));
        return i < 0 ? null : (DayOfWeek)i;
    }

    /// <summary>Lo que hay en .env.prod; una variable vacía o mal escrita toma su valor por omisión (Problems lo reporta).</summary>
    public static BackupSettings Read(IReadOnlyDictionary<string, string> env) => new(
        ParseStart(Value(env, "BACKUP_START")) ?? Default.Start,
        ParseHours(Value(env, "BACKUP_EVERY_HOURS")) ?? Default.EveryHours,
        ParseType(Value(env, "BACKUP_TYPE")) ?? Default.Type,
        ParseDay(Value(env, "BACKUP_FULL_DAY")) ?? Default.FullDay);

    public static IReadOnlyList<string> Problems(IReadOnlyDictionary<string, string> env)
    {
        var problems = new List<string>();
        if (Value(env, "BACKUP_START") is { } s && ParseStart(s) is null) problems.Add("BACKUP_START debe ser una hora HH:mm (por ejemplo 02:00).");
        if (Value(env, "BACKUP_EVERY_HOURS") is { } h && ParseHours(h) is null)
            problems.Add($"BACKUP_EVERY_HOURS debe ser {string.Join(", ", ValidHours)} (para repetirse igual cada día).");
        if (Value(env, "BACKUP_TYPE") is { } t && ParseType(t) is null) problems.Add("BACKUP_TYPE debe ser completo o diferencial.");
        if (Value(env, "BACKUP_FULL_DAY") is { } d && ParseDay(d) is null) problems.Add("BACKUP_FULL_DAY debe ser un día: lunes … domingo.");
        return problems;
    }

    /// <summary>Horas del día en que corre, desde la primera.</summary>
    public IReadOnlyList<int> Hours => Enumerable.Range(0, 24 / EveryHours).Select(i => (Start.Hour + i * EveryHours) % 24).Order().ToList();

    public string Times => string.Join(", ", Hours.Select(h => $"{h:00}:{Start.Minute:00}"));

    /// <summary>Línea corta para los paneles: "02:00 cada 24 h · diferencial, completo el domingo".</summary>
    public string Describe() =>
        $"{Start:HH\\:mm} cada {EveryHours} h · " + (Type == BackupKind.Completo ? "completo" : $"diferencial, completo el {DayNames[(int)FullDay]}");

    /// <summary>Sin respaldo nuevo en un periodo y un margen: la tarea programada no está corriendo.</summary>
    public TimeSpan MaxAge => TimeSpan.FromHours(EveryHours + 2);

    /// <summary>
    /// Qué toca ahora. Completo si así se configuró, si no hay completo, si es el día del completo y aún no hay uno de hoy,
    /// o si el último completo tiene más de 7 días (el servidor estaba apagado ese día).
    /// </summary>
    public BackupKind Decide(string? lastFull, DateTime now)
    {
        if (Type == BackupKind.Completo || BackupFiles.ParseStamp(lastFull) is not { } last) return BackupKind.Completo;
        if (now.DayOfWeek == FullDay && last.Date != now.Date) return BackupKind.Completo;
        return now - last > TimeSpan.FromDays(7) ? BackupKind.Completo : BackupKind.Diferencial;
    }

    /// <summary>Línea de crontab: minuto, horas separadas por coma, todos los días.</summary>
    public string CronLine(string exe, string root, string log) =>
        $"{Start.Minute} {string.Join(',', Hours)} * * * TECNM_ROOT=\"{root}\" \"{exe}\" respaldar >> \"{log}\" 2>&1";
}

/// <summary>Respaldo programado: la tarea de Windows y el aviso de que no ha corrido.</summary>
internal static class BackupSchedule
{
    public static bool IsStale(string? lastStamp, DateTime now, BackupSettings? settings = null) =>
        BackupFiles.ParseStamp(lastStamp) is not { } last || now - last > (settings ?? BackupSettings.Default).MaxAge;

    /// <summary>
    /// Tarea del Programador de tareas. "schtasks /SC DAILY" deja activas "solo con corriente" y sin recuperar la hora
    /// perdida, así que en una laptop en batería o suspendida a la hora del respaldo nunca corría (resultado 0x800710E0).
    /// Aquí: corre en batería y, si a esa hora estaba apagada o suspendida, corre en cuanto vuelve (StartWhenAvailable).
    /// Con menos de 24 h se repite cada BACKUP_EVERY_HOURS durante el día. Usa la sesión del usuario (InteractiveToken)
    /// porque Docker Desktop vive en esa sesión.
    /// </summary>
    public static string WindowsTaskXml(string exe, string root, DateTime today, BackupSettings? settings = null)
    {
        var s = settings ?? BackupSettings.Default;
        var repetition = s.EveryHours == 24 ? "" :
            $"<Repetition><Interval>PT{s.EveryHours}H</Interval><Duration>P1D</Duration><StopAtDurationEnd>false</StopAtDurationEnd></Repetition>";
        return $"""
        <?xml version="1.0" encoding="UTF-16"?>
        <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
          <RegistrationInfo><Description>Respaldo de TecNM Inventario (tecnm respaldar): {SecurityElement.Escape(s.Describe())}.</Description></RegistrationInfo>
          <Triggers>
            <CalendarTrigger>
              {repetition}
              <StartBoundary>{today:yyyy-MM-dd}T{s.Start:HH\:mm}:00</StartBoundary>
              <Enabled>true</Enabled>
              <ScheduleByDay><DaysInterval>1</DaysInterval></ScheduleByDay>
            </CalendarTrigger>
          </Triggers>
          <Principals><Principal id="Author"><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal></Principals>
          <Settings>
            <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
            <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
            <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
            <StartWhenAvailable>true</StartWhenAvailable>
            <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
            <IdleSettings><StopOnIdleEnd>false</StopOnIdleEnd><RestartOnIdle>false</RestartOnIdle></IdleSettings>
            <AllowStartOnDemand>true</AllowStartOnDemand>
            <Enabled>true</Enabled>
            <ExecutionTimeLimit>PT1H</ExecutionTimeLimit>
            <RestartOnFailure><Interval>PT15M</Interval><Count>3</Count></RestartOnFailure>
          </Settings>
          <Actions Context="Author">
            <Exec>
              <Command>{SecurityElement.Escape(exe)}</Command>
              <Arguments>respaldar</Arguments>
              <WorkingDirectory>{SecurityElement.Escape(root)}</WorkingDirectory>
            </Exec>
          </Actions>
        </Task>
        """;
    }
}

/// <summary>database/.env.prod: generación con secretos aleatorios y validación.</summary>
internal static class ProdEnv
{
    public const int MinDbPassword = 24;
    public const int MinJwtSecret = 64;

    /// <summary>Los dos dominios institucionales que acepta LoginControl; se cambian con tecnm admin --domains.</summary>
    public const string DefaultDomains = "itsmva.edu.mx,monclova.tecnm.mx";

    public static string Generate(string publicHost, string adminEmails = "", string domains = DefaultDomains) => string.Join('\n',
        "# Generado por tecnm. No se versiona ni se comparte.",
        $"PUBLIC_HOST={publicHost}",
        // Quién entra como ADMIN y con qué dominios de correo (listas separadas por comas); se entra solo por LoginControl.
        $"ADMIN_EMAILS={adminEmails}",
        $"ALLOWED_EMAIL_DOMAINS={domains}",
        $"WEB_PORT={PortRules.DefaultWeb}",
        $"API_PORT={PortRules.DefaultApi}",
        "DB_PORT=",
        "POSTGRES_USER=tecnm_prod",
        "POSTGRES_DB=tecnm_inventario",
        $"POSTGRES_PASSWORD={Secret(32)}",
        $"JWT_SECRET={Secret(64)}",
        // Respaldo: primera hora del día, cada cuántas horas, tipo y día del completo (tecnm schedule-backup lo aplica).
        "BACKUP_START=02:00",
        "BACKUP_EVERY_HOURS=24",
        "BACKUP_TYPE=diferencial",
        "BACKUP_FULL_DAY=domingo",
        "");

    // Base64 URL: sin ';', comillas ni '=' que rompan la cadena de conexión o el .env.
    public static string Secret(int bytes) =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(bytes)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public static Dictionary<string, string> Parse(string text) => text
        .Split('\n')
        .Select(l => l.Trim())
        .Where(l => l.Length > 0 && !l.StartsWith('#') && l.Contains('='))
        .Select(l => (Key: l[..l.IndexOf('=')].Trim(), Value: Unquote(l[(l.IndexOf('=') + 1)..].Trim())))
        .GroupBy(p => p.Key)
        .ToDictionary(g => g.Key, g => g.Last().Value);

    // Sin comillas simples, docker compose toma $x como variable y corta en " #".
    private static string Quote(string value) => value.IndexOfAny(['$', '#', '"', '\\', ' ']) < 0 ? value : $"'{value}'";

    private static string Unquote(string value) => value.Length >= 2 && value[0] == '\'' && value[^1] == '\'' ? value[1..^1] : value;

    /// <summary>Cambia (o agrega al final) una variable conservando el resto del archivo y sus comentarios.</summary>
    public static string Set(string text, string key, string value)
    {
        if (value.Contains('\'') || value.Contains('\n') || value.Contains('\r'))
            throw CliException.Usage($"{key} no puede llevar comillas simples ni saltos de línea.");
        value = Quote(value);
        var lines = text.Split('\n').ToList();
        var i = lines.FindIndex(l => l.TrimStart().StartsWith(key + "=", StringComparison.Ordinal));
        if (i >= 0) lines[i] = $"{key}={value}";
        else
        {
            if (lines.Count > 0 && lines[^1].Length == 0) lines.RemoveAt(lines.Count - 1);
            lines.Add($"{key}={value}");
            lines.Add("");
        }
        return string.Join('\n', lines);
    }

    public static string[] SplitList(string? value) => (value ?? "")
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(v => v.ToLowerInvariant()).Distinct().ToArray();

    /// <summary>Acceso por LoginControl: al menos un ADMIN y todos con correo de un dominio permitido. Vacío = válido.</summary>
    public static IReadOnlyList<string> AccessProblems(IReadOnlyDictionary<string, string> env)
    {
        var domains = SplitList(env.GetValueOrDefault("ALLOWED_EMAIL_DOMAINS"));
        var admins = SplitList(env.GetValueOrDefault("ADMIN_EMAILS"));
        var problems = new List<string>();
        if (domains.Length == 0) problems.Add("Falta ALLOWED_EMAIL_DOMAINS (dominios de correo institucional, separados por comas).");
        problems.AddRange(domains.Where(d => !System.Text.RegularExpressions.Regex.IsMatch(d, @"^[a-z0-9]([a-z0-9.-]*[a-z0-9])?$"))
            .Select(d => $"Dominio no válido: {d} (sin @)."));
        if (admins.Length == 0) problems.Add("Falta ADMIN_EMAILS (al menos un correo de administrador).");
        problems.AddRange(admins.Where(a => !System.Text.RegularExpressions.Regex.IsMatch(a, @"^[^@\s]+@[^@\s]+$")
                || (domains.Length > 0 && !domains.Contains(a[(a.IndexOf('@') + 1)..])))
            .Select(a => $"El correo {a} no es válido o no pertenece a un dominio permitido."));
        return problems;
    }

    /// <summary>Conexión con LoginControl, el único acceso (mismas reglas que SecurityStartupValidator de la API). Vacío = válido.</summary>
    public static IReadOnlyList<string> CentralLoginProblems(IReadOnlyDictionary<string, string> env)
    {
        var problems = new[] { "LOGINCONTROL_BASE_URL", "LOGINCONTROL_MODULE_ID", "LOGINCONTROL_API_KEY" }
            .Where(k => string.IsNullOrWhiteSpace(env.GetValueOrDefault(k))).Select(k => $"Falta {k}.").ToList();
        var url = env.GetValueOrDefault("LOGINCONTROL_BASE_URL");
        if (string.IsNullOrWhiteSpace(url)) return problems;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            problems.Add("LOGINCONTROL_BASE_URL debe ser una URL https completa.");
        else if (uri.IsLoopback)
            problems.Add("LOGINCONTROL_BASE_URL no puede ser localhost: dentro del contenedor de la API apunta a sí mismo.");
        return problems;
    }

    /// <summary>Problemas que impiden instalar o actualizar (vacío = válido). Nunca incluye los valores.</summary>
    public static IReadOnlyList<string> Problems(IReadOnlyDictionary<string, string> env)
    {
        var problems = new List<string>();
        foreach (var key in new[] { "PUBLIC_HOST", "POSTGRES_USER", "POSTGRES_DB", "POSTGRES_PASSWORD", "JWT_SECRET" })
            if (!env.TryGetValue(key, out var v) || string.IsNullOrWhiteSpace(v))
                problems.Add($"Falta {key}.");
        if (env.TryGetValue("POSTGRES_PASSWORD", out var pw) && pw.Length is > 0 and < MinDbPassword)
            problems.Add($"POSTGRES_PASSWORD es débil: mínimo {MinDbPassword} caracteres.");
        problems.AddRange(PortRules.Problems(PortRules.Read(env)));
        if (env.TryGetValue("JWT_SECRET", out var jwt) && jwt.Length is > 0 and < MinJwtSecret)
            problems.Add($"JWT_SECRET es débil: mínimo {MinJwtSecret} caracteres.");
        problems.AddRange(BackupSettings.Problems(env));
        return problems;
    }
}

/// <summary>CA propia y certificado del servidor (sin librerías: System.Security.Cryptography).</summary>
internal static class Certificates
{
    public const string CaCert = "ca.crt";
    public const string CaKey = "ca.key";
    public const string ServerCert = "server.crt";
    public const string ServerKey = "server.key";

    // 825 días: el máximo que aceptan Apple/Chrome para certificados de servidor.
    public const int ServerDays = 825;

    /// <summary>Crea la CA si no existe y emite el certificado del servidor para el host (IP o nombre) y localhost.</summary>
    public static void Issue(string dir, string publicHost, DateTimeOffset now)
    {
        Directory.CreateDirectory(dir);
        using var ca = LoadOrCreateCa(dir, now);

        using var key = RSA.Create(2048);
        var request = new CertificateRequest($"CN={publicHost}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(
            X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(
            new OidCollection { new Oid("1.3.6.1.5.5.7.3.1") }, false));
        request.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(request.PublicKey, false));
        request.CertificateExtensions.Add(X509AuthorityKeyIdentifierExtension.CreateFromCertificate(ca, true, false));

        var san = new SubjectAlternativeNameBuilder();
        if (IPAddress.TryParse(publicHost, out var ip)) san.AddIpAddress(ip); else san.AddDnsName(publicHost);
        if (publicHost != "localhost") san.AddDnsName("localhost");
        san.AddIpAddress(IPAddress.Loopback);
        request.CertificateExtensions.Add(san.Build());

        using var server = request.Create(ca, now.AddDays(-1), now.AddDays(ServerDays), RandomNumberGenerator.GetBytes(16));
        // nginx recibe la cadena completa: servidor + CA.
        WriteSecret(Path.Combine(dir, ServerKey), key.ExportPkcs8PrivateKeyPem());
        File.WriteAllText(Path.Combine(dir, ServerCert), server.ExportCertificatePem() + "\n" + ca.ExportCertificatePem() + "\n");
    }

    private static X509Certificate2 LoadOrCreateCa(string dir, DateTimeOffset now)
    {
        var certPath = Path.Combine(dir, CaCert);
        var keyPath = Path.Combine(dir, CaKey);
        if (File.Exists(certPath) && File.Exists(keyPath))
            return X509Certificate2.CreateFromPemFile(certPath, keyPath);

        using var key = RSA.Create(3072);
        var request = new CertificateRequest("CN=TecNM Inventario CA, O=TecNM", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, true, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        request.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(request.PublicKey, false));
        using var ca = request.CreateSelfSigned(now.AddDays(-1), now.AddYears(10));
        WriteSecret(keyPath, key.ExportPkcs8PrivateKeyPem());
        File.WriteAllText(certPath, ca.ExportCertificatePem() + "\n");
        return X509Certificate2.CreateFromPemFile(certPath, keyPath);
    }

    /// <summary>Primer certificado (el del servidor) del archivo PEM, o null.</summary>
    public static X509Certificate2? ReadServer(string dir)
    {
        var path = Path.Combine(dir, ServerCert);
        return File.Exists(path) ? X509Certificate2.CreateFromPem(File.ReadAllText(path)) : null;
    }

    /// <summary>Valida la cadena contra la CA propia (si existe ca.crt) o contra los certificados del sistema.</summary>
    public static bool IsTrusted(X509Certificate2 certificate, string dir)
    {
        var caPath = Path.Combine(dir, CaCert);
        using var chain = new X509Chain();
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        if (File.Exists(caPath))
        {
            chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
            chain.ChainPolicy.CustomTrustStore.Add(X509Certificate2.CreateFromPem(File.ReadAllText(caPath)));
        }
        return chain.Build(certificate);
    }

    /// <summary>Archivo legible solo por el dueño en Linux (en Windows hereda los permisos de la carpeta).</summary>
    public static void WriteSecret(string path, string content)
    {
        File.WriteAllText(path, content);
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
    }
}

/// <summary>Asistente IA: OmniRoute (servicio "omniroute", perfil "ia") delante de proveedores externos.</summary>
internal static class AiGateway
{
    public const string Profile = "ia";
    public const string Service = "omniroute";
    /// <summary>Panel y API publicados solo en 127.0.0.1 del servidor (docker-compose.prod.yml).</summary>
    public const string LocalUrl = "http://127.0.0.1:20128";
    public const string DefaultModel = "tecnm-asistente";

    /// <summary>Combo recomendado por F0 (odd/tasks/ia-omniroute.md): mejor calidad primero, el resto de respaldo.</summary>
    public static readonly string[] DefaultComboModels =
        ["nvidia/nvidia/nemotron-3.5-super-vl-120b-a12b", "gemini/gemini-3.1-flash-lite", "nvidia/nvidia/nemotron-3.5-lightning-30b-a3b"];

    /// <summary>Modelos recomendados de un proveedor (vacío si no es uno de los que probó F0).</summary>
    public static string[] DefaultModelsFor(string provider) =>
        DefaultComboModels.Where(m => m.StartsWith(provider + "/", StringComparison.Ordinal)).ToArray();

    private static readonly (string Key, int Bytes)[] Secrets =
        [("OMNIROUTE_PASSWORD", 32), ("OMNIROUTE_JWT_SECRET", 64), ("OMNIROUTE_API_KEY_SECRET", 64)];

    /// <summary>¿.env.prod tiene encendido el perfil de IA?</summary>
    public static bool Enabled(IReadOnlyDictionary<string, string> env) =>
        env.TryGetValue("COMPOSE_PROFILES", out var p) && p.Split(',').Select(s => s.Trim()).Contains(Profile);

    /// <summary>Agrega los secretos de OmniRoute que falten; nunca cambia uno existente (cifran lo guardado en su volumen).</summary>
    public static string WithSecrets(string envText)
    {
        var env = ProdEnv.Parse(envText);
        foreach (var (key, bytes) in Secrets)
            if (string.IsNullOrEmpty(env.GetValueOrDefault(key))) envText = ProdEnv.Set(envText, key, ProdEnv.Secret(bytes));
        return envText;
    }
}
