using System.Text;

namespace TecnmCli;

/// <summary>
/// Primera preparación del sandbox en un clon nuevo: database/.env con secretos aleatorios, BD de desarrollo
/// con el esquema y los scripts aplicados, y un administrador. Cada paso se salta si ya está hecho.
/// </summary>
internal static class SandboxSetup
{
    public const int DbPort = 5433;

    // Secretos que database/.env debe tener con valor; los genera el CLI, nadie los escribe a mano.
    private static readonly (string Key, int Bytes)[] Secrets =
        [("POSTGRES_PASSWORD", 32), ("JWT_SECRET", 64), ("OMNIROUTE_PASSWORD", 32), ("OMNIROUTE_JWT_SECRET", 64), ("OMNIROUTE_API_KEY_SECRET", 64)];

    // Solo desarrollo: ubicaciones y catálogo de ejemplo (idempotentes, sin variables).
    private static readonly string[] DevScripts = ["scripts/seed-locations-demo.sql", "scripts/seed-assistant-demo.sql"];

    /// <summary>Texto de database/.env con todos los secretos puestos (conserva los que ya tenían valor y los comentarios).</summary>
    public static string EnsureEnv(string? current, string example)
    {
        var text = string.IsNullOrWhiteSpace(current) ? example : current;
        var env = ProdEnv.Parse(text);
        foreach (var (key, bytes) in Secrets)
            if (string.IsNullOrEmpty(env.GetValueOrDefault(key))) text = ProdEnv.Set(text, key, ProdEnv.Secret(bytes));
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
        return EnsureSchema(d.Root, env) && EnsureAdmin(d, env) ? env : null;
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
        if (Query(env, "SELECT to_regclass('inventario.assets') IS NOT NULL;").EndsWith('t')) return true;
        Ui.Title("Preparando la BD de desarrollo (primera vez)");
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

    /// <summary>Una cuenta de prueba por rol. Usuarios y correos ficticios (@test.local), solo para la BD de desarrollo.</summary>
    public static readonly (string User, string Role)[] RoleUsers =
        [("sbx_admin", "ADMIN"), ("sbx_tecnico", "TECNICO"), ("sbx_responsable", "RESPONSABLE_AREA"), ("sbx_usuario", "USUARIO_GENERAL")];

    public static string CredentialsFile(string root) => Path.Combine(root, "database", "sandbox-credenciales.txt");

    /// <summary>Contraseñas guardadas (usuario=contraseña); las que falten se generan. Persisten entre ejecuciones.</summary>
    public static Dictionary<string, string> EnsureCredentials(string? fileText, out string text)
    {
        var known = ProdEnv.Parse(fileText ?? "");
        text = fileText ?? "# Cuentas de PRUEBA del sandbox (solo BD de desarrollo). No se versiona: nunca uses estas contraseñas en producción.\n";
        foreach (var (user, _) in RoleUsers)
            if (string.IsNullOrEmpty(known.GetValueOrDefault(user)))
            {
                known[user] = ProdEnv.Secret(12);
                text = ProdEnv.Set(text, user, known[user]);
            }
        return known;
    }

    public static void PrintCredentials(string root)
    {
        var file = CredentialsFile(root);
        if (!File.Exists(file)) return;
        var passwords = ProdEnv.Parse(File.ReadAllText(file));
        Ui.Title("Cuentas de prueba del sandbox (persisten entre ejecuciones)");
        foreach (var (user, role) in RoleUsers)
            Ui.Info($"  {role,-17} {user,-16} {passwords.GetValueOrDefault(user, "?")}");
        Ui.Info($"  Guardadas en database/{Path.GetFileName(file)} (no se versiona).");
    }

    private static bool EnsureAdmin(Deployment d, Dictionary<string, string> env)
    {
        var file = CredentialsFile(d.Root);
        var passwords = EnsureCredentials(File.Exists(file) ? File.ReadAllText(file) : null, out var text);
        if (!File.Exists(file) || text != File.ReadAllText(file)) Certificates.WriteSecret(file, text);

        foreach (var (user, role) in RoleUsers)
        {
            // Solo las que no existen: si alguien cambió la contraseña desde la aplicación, no se le pisa.
            if (Query(env, $"SELECT count(*) FROM inventario.app_users WHERE username = '{user}';") is not "0") continue;
            if (!d.CreateAdmin(user, $"{user}@test.local", user, "prueba", passwords[user], extra => Psql(env, extra), role)) return false;
        }
        return true;
    }
}
