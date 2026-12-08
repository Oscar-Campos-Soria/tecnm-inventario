using System.Text;

namespace TecnmCli;

/// <summary>
/// Primera preparación del sandbox en un clon nuevo: database/.env con secretos aleatorios, BD de desarrollo
/// con el esquema y los scripts aplicados, y la configuración del simulador de LoginControl. Cada paso se salta si ya está hecho.
/// </summary>
internal static class SandboxSetup
{
    public const int DbPort = 5433;

    // Secretos que database/.env debe tener con valor; los genera el CLI, nadie los escribe a mano.
    private static readonly (string Key, int Bytes)[] Secrets =
        [("POSTGRES_PASSWORD", 32), ("JWT_SECRET", 64), ("SANDBOX_DEV_API_KEY", 32), ("OMNIROUTE_PASSWORD", 32), ("OMNIROUTE_JWT_SECRET", 64), ("OMNIROUTE_API_KEY_SECRET", 64)];

    // Solo desarrollo: ubicaciones y catálogo de ejemplo (idempotentes, sin variables).
    private static readonly string[] DevScripts = ["scripts/seed-locations-demo.sql", "scripts/seed-assistant-demo.sql"];

    /// <summary>Texto de database/.env con todos los secretos puestos (conserva los que ya tenían valor y los comentarios).</summary>
    public static string EnsureEnv(string? current, string example)
    {
        var text = string.IsNullOrWhiteSpace(current) ? example : current;
        var env = ProdEnv.Parse(text);
        foreach (var (key, bytes) in Secrets)
            if (string.IsNullOrEmpty(env.GetValueOrDefault(key))) text = ProdEnv.Set(text, key, ProdEnv.Secret(bytes));
        // Identificador del módulo para el simulador de LoginControl (un GUID).
        if (string.IsNullOrEmpty(env.GetValueOrDefault("SANDBOX_MODULE_ID"))) text = ProdEnv.Set(text, "SANDBOX_MODULE_ID", Guid.NewGuid().ToString());
        return text;
    }

    /// <summary>Deja lista la BD de desarrollo y devuelve su .env; null si algo falló (ya se explicó).</summary>
    public static Dictionary<string, string>? Prepare(Deployment d)
    {
        var envFile = Path.Combine(d.Root, "database", ".env");
        var example = Path.Combine(d.Root, "database", ".env.example");
        var existing = File.Exists(envFile) ? File.ReadAllText(envFile) : null;
        var text = EnsureEnv(existing, File.ReadAllText(example));
        if (text != existing)
        {
            Certificates.WriteSecret(envFile, text);
            Ui.Ok(existing is null ? "database/.env creado con contraseñas aleatorias (no se muestran)." : "database/.env completado con los secretos que faltaban.");
        }
        var env = ProdEnv.Parse(text);

        if (Shell.Stream("docker", ["compose", "-f", Path.Combine(d.Root, "database", "docker-compose.yml"), "up", "-d", "--wait", "db"]) != 0)
        {
            Ui.Error("No se pudo levantar la BD de desarrollo.");
            return null;
        }
        return EnsureSchema(d.Root, env) ? env : null;
    }

    internal static string[] Psql(Dictionary<string, string> env, params string[] extra) =>
        ["exec", "-i", SandboxData.Container, "psql", "-t", "-A", "-q", "-v", "ON_ERROR_STOP=1",
         "-U", env.GetValueOrDefault("POSTGRES_USER", "tecnm_dev"), "-d", env.GetValueOrDefault("POSTGRES_DB", "tecnm_inventario"), .. extra];

    private static string Query(Dictionary<string, string> env, string sql)
    {
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(sql));
        return Shell.Capture("docker", Psql(env), input).Output.Trim();
    }

    private static bool EnsureSchema(string root, Dictionary<string, string> env)
    {
        // Siempre (son idempotentes, como en Update): una BD de una versión anterior recibe las migraciones nuevas.
        var first = !Query(env, "SELECT to_regclass('inventario.assets') IS NOT NULL;").EndsWith('t');
        Ui.Title(first ? "Preparando la BD de desarrollo (primera vez)" : "Aplicando migraciones a la BD de desarrollo");
        var scripts = SqlScripts.ProductionOrder(File.ReadAllText(Path.Combine(root, "scripts", "README.md"))).Concat(DevScripts);
        foreach (var script in scripts)
        {
            using var file = File.OpenRead(Path.Combine(root, script));
            var (code, output) = Shell.Capture("docker", Psql(env), file);
            if (code != 0) { Ui.Error($"{script} falló: {output.Trim()}"); return false; }
            Ui.Ok(script);
        }
        return true;
    }

    // Correos de prueba (dominio ficticio): el rol sale de Auth:AdminEmails en cada login, no de una cuenta guardada.
    public const string AdminEmail = "admin@test.local";
    public const string UserEmail = "usuario@test.local";
    public const string ApiUrl = "http://localhost:5112";

    /// <summary>
    /// LoginControl del sandbox: el de pruebas del usuario si database/.env trae SANDBOX_LOGINCONTROL_BASE_URL, _MODULE_ID y _API_KEY;
    /// si no, el simulador (DevStub) del propio backend, que implementa el mismo contrato.
    /// </summary>
    public static Dictionary<string, string> LoginControlEnv(IReadOnlyDictionary<string, string> env)
    {
        var real = new[] { "BASE_URL", "MODULE_ID", "API_KEY" }.Select(k => env.GetValueOrDefault("SANDBOX_LOGINCONTROL_" + k, "")).ToArray();
        var useReal = real.All(v => v.Length > 0);
        return new Dictionary<string, string>
        {
            ["Auth__LoginControl__DevStub"] = useReal ? "false" : "true",
            ["Auth__LoginControl__BaseUrl"] = useReal ? real[0] : ApiUrl,
            ["Auth__LoginControl__ModuleId"] = useReal ? real[1] : env["SANDBOX_MODULE_ID"],
            ["Auth__LoginControl__ApiKey"] = useReal ? real[2] : env["SANDBOX_DEV_API_KEY"],
            ["Auth__AllowedEmailDomains__0"] = "test.local",
            ["Auth__AdminEmails__0"] = AdminEmail,
            ["Auth__LoginControl__DevAdminEmail"] = AdminEmail,
            ["Auth__LoginControl__DevUserEmail"] = UserEmail,
        };
    }

    /// <summary>Cómo entrar al sandbox: con el simulador, una URL por rol; con un LoginControl real, desde su panel.</summary>
    public static void PrintLaunchUrls(IReadOnlyDictionary<string, string> env)
    {
        Ui.Title("Entrar al sandbox (LoginControl)");
        if (LoginControlEnv(env)["Auth__LoginControl__DevStub"] == "false")
        {
            Ui.Info($"Entra desde el panel de tu LoginControl de pruebas ({env["SANDBOX_LOGINCONTROL_BASE_URL"]}); {AdminEmail} entra como ADMIN y cualquier otro correo de test.local, como USUARIO_GENERAL.");
            return;
        }
        Ui.Info($"  ADMIN:            {Sandbox.WebUrl}/api/modules/dev-launch?email={AdminEmail}");
        Ui.Info($"  USUARIO_GENERAL:  {Sandbox.WebUrl}/api/modules/dev-launch?email={UserEmail}");
        Ui.Info("  Cualquier otro correo @test.local entra como USUARIO_GENERAL (solo la API en Development; sin contraseñas).");
    }
}
