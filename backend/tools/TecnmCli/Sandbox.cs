using System.Diagnostics;

namespace TecnmCli;

/// <summary>
/// Modo desarrollo en este equipo: BD de desarrollo (database/docker-compose.yml),
/// API con dotnet run (localhost:5112) y pantallas con npm run dev (localhost:5173).
/// No toca producción. Requiere .NET SDK, Node y database/.env.
/// </summary>
internal static class Sandbox
{
    private const string ApiHealth = "http://localhost:5112/api/health";
    public const string WebUrl = "http://localhost:5173";

    /// <summary>Completo = API y pantallas escuchando; si falta una, Run arranca solo esa.</summary>
    public static bool IsRunning => PortRules.IsListening(5112) && PortRules.IsListening(5173);

    public static bool Run(Deployment d)
    {
        var root = d.Root;
        Ui.Title("Sandbox (modo desarrollo)");
        // Docker solo lo usa la base de datos; la API y las pantallas corren con estas dos herramientas.
        foreach (var (tool, site) in new[] { ("dotnet", "dotnet.microsoft.com/download (.NET 10 SDK)"), ("node", "nodejs.org (Node 22)") })
            if (Shell.Capture(tool, ["--version"]).Code != 0)
            {
                Ui.Error($"El sandbox necesita {tool} y no está instalado: {site}.");
                return false;
            }
        if (SandboxSetup.Prepare(d) is not { } dev) return false;
        // La API de desarrollo recibe sus secretos por variables de entorno: sin user-secrets que configurar a mano.
        var apiEnv = new Dictionary<string, string>
        {
            ["ASPNETCORE_ENVIRONMENT"] = "Development",
            ["ConnectionStrings__DefaultConnection"] = $"Host=localhost;Port={SandboxSetup.DbPort};Database={dev.GetValueOrDefault("POSTGRES_DB", "tecnm_inventario")};" +
                $"Username={dev.GetValueOrDefault("POSTGRES_USER", "tecnm_dev")};Password={dev["POSTGRES_PASSWORD"]}",
            ["Jwt__Secret"] = dev["JWT_SECRET"],
            ["Jwt__Issuer"] = "tecnm-inventario",
            ["Jwt__Audience"] = "tecnm-inventario",
        };
        var ai = d.SandboxAiEnv();
        foreach (var (key, value) in ai) apiEnv[key] = value;
        foreach (var (key, value) in SandboxSetup.LoginControlEnv(dev)) apiEnv[key] = value;
        Ui.Info(ai.Count > 0
            ? "Asistente IA: usa el OmniRoute del sistema instalado (debe estar encendido)."
            : "Asistente IA: sin clave; corre \"tecnm ai install\" para usarlo aquí.");

        var logDir = Path.Combine(Path.GetTempPath(), "tecnm-sandbox");
        Directory.CreateDirectory(logDir);
        var started = new List<Process>();
        try
        {
            if (Shell.IsHealthy(ApiHealth, certDir: ""))
                Ui.Info("La API de desarrollo ya estaba corriendo: se reutiliza.");
            else
                started.Add(Launch("dotnet", ["run", "--project", Path.Combine(root, "backend", "TecnmInventario.Api.csproj")],
                    root, Path.Combine(logDir, "api.log"), apiEnv));

            if (Responds(WebUrl))
                Ui.Info("Las pantallas de desarrollo ya estaban corriendo: se reutilizan.");
            else
            {
                var frontend = Path.Combine(root, "frontend");
                if (!Directory.Exists(Path.Combine(frontend, "node_modules")))
                {
                    if (Shell.Stream(Npm, NpmArgs("install"), frontend) != 0)
                    {
                        Ui.Error("npm install falló: revisa la salida de arriba y vuelve a intentar.");
                        return false;
                    }
                }
                // vite directo con node (no npm run dev): un solo proceso que se puede cerrar.
                // Con npm en Windows la cadena cmd -> npm -> cmd -> node deja a vite huérfano.
                started.Add(Launch("node", [Path.Combine("node_modules", "vite", "bin", "vite.js")], frontend, Path.Combine(logDir, "web.log")));
            }

            Ui.Progress("Esperando a la API");
            // Si un proceso que lanzamos ya murió, no tiene caso esperar los 3 minutos.
            for (var i = 0; i < 90 && !Shell.IsHealthy(ApiHealth, "") && !started.Any(p => p.HasExited); i++)
            {
                Ui.Progress(".");
                Thread.Sleep(2000);
            }
            Ui.Progress("\n");
            if (!Shell.IsHealthy(ApiHealth, ""))
            {
                Ui.Error($"La API no respondió. Revisa los logs en {logDir}.");
                return false;
            }

            Ui.Ok($"Sandbox en {WebUrl} (API en http://localhost:5112). Logs en {logDir}.");
            SandboxSetup.PrintLaunchUrls(dev);
            if (!Console.IsInputRedirected) Shell.OpenBrowser(WebUrl);
            if (Console.IsInputRedirected)
            {
                // Modo directo (agentes, scripts): sin teclado, corre hasta Ctrl+C o hasta que maten el proceso.
                Ui.Info("Corriendo. Ctrl+C para detener el sandbox.");
                using var stop = new ManualResetEventSlim();
                Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Set(); };
                stop.Wait();
            }
            else
            {
                Console.Write("Presiona Enter para detener el sandbox…");
                Console.ReadLine();
            }
            return true;
        }
        finally
        {
            foreach (var process in started)
            {
                if (!process.HasExited) process.Kill(entireProcessTree: true);
                process.Dispose();
            }
            if (started.Count > 0) Ui.Ok("Procesos del sandbox detenidos. La BD de desarrollo sigue en Docker.");
        }
    }

    /// <summary>Sin clave no se pasa nada: quedan los valores de appsettings o user-secrets.</summary>
    internal static Dictionary<string, string> AiEnv(IReadOnlyDictionary<string, string> prod)
    {
        var env = new Dictionary<string, string>();
        if (prod.GetValueOrDefault("IA_API_KEY") is not { Length: > 0 } key) return env;
        env["Ia__ApiKey"] = key;
        if (prod.GetValueOrDefault("IA_MODEL") is { Length: > 0 } model) env["Ia__Model"] = model;
        return env;
    }

    // npm install: en Windows npm es un .cmd y se lanza a través de cmd.exe.
    private static string Npm => OperatingSystem.IsWindows() ? "cmd.exe" : "npm";
    private static string[] NpmArgs(params string[] args) => OperatingSystem.IsWindows() ? ["/c", "npm", .. args] : args;

    private static Process Launch(string file, IEnumerable<string> args, string cwd, string logFile, Dictionary<string, string>? env = null)
    {
        var psi = new ProcessStartInfo(file)
        {
            WorkingDirectory = cwd,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var arg in args) psi.ArgumentList.Add(arg);
        foreach (var (key, value) in env ?? []) psi.Environment[key] = value;
        // El log se abre antes de arrancar: si fallara después, quedaría un proceso huérfano.
        var log = OpenLog(logFile);
        var process = Process.Start(psi)!;
        process.OutputDataReceived += (_, e) => { if (e.Data is not null) lock (log) log.WriteLine(e.Data); };
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) lock (log) log.WriteLine(e.Data); };
        process.Exited += (_, _) => log.Dispose();
        process.EnableRaisingEvents = true;
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        return process;
    }

    /// <summary>Si otro sandbox tiene ocupado el log, escribe en uno con la hora en el nombre.</summary>
    internal static StreamWriter OpenLog(string path)
    {
        try { return new StreamWriter(path, append: false) { AutoFlush = true }; }
        catch (IOException)
        {
            var other = Path.ChangeExtension(path, $"{DateTime.Now:HHmmssfff}.log");
            return new StreamWriter(other, append: false) { AutoFlush = true };
        }
    }

    private static bool Responds(string url)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
        try { return client.GetAsync(url).GetAwaiter().GetResult().IsSuccessStatusCode; }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { return false; }
    }
}
