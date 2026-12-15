using System.Text.Json;

namespace TecnmCli;

/// <summary>Resultado de un comando directo: si salió bien y los datos para --json.</summary>
internal sealed record CommandResult(bool Ok, object? Data = null, string FailCode = "OPERATION_FAILED");

/// <summary>
/// Modo directo: "tecnm status", "tecnm backup list --json"… Nunca pregunta nada (salvo --code-stdin escrito a mano)
/// y llama a las mismas operaciones de Deployment que el menú. Con --json escribe un solo objeto en stdout.
/// </summary>
internal static class Commands
{
    public static readonly (string Usage, string Description)[] Help =
    [
        ("menu", "Menú interactivo (también: tecnm sin argumentos)"),
        ("status", "Contenedores, salud, URL, certificado, último respaldo e IA (sale con 1 si no está en línea)"),
        ("start | stop | restart", "Iniciar, detener o reiniciar el sistema"),
        ("logs [--tail N]", "Últimas líneas de api y web (80 por omisión)"),
        ("install [--host IP] [--admin-emails A,B] [--domains D]", "Instalar por primera vez (host: la IP detectada si no se indica; los accesos se pueden capturar después)"),
        ("update --yes", "Respaldar, reconstruir y reiniciar con el código actual"),
        ("backup [--tipo completo|diferencial]", "Respaldar ahora (base de datos y documentos); sin --tipo, lo que toque según BACKUP_TYPE"),
        ("backup list", "Respaldos disponibles"),
        ("restore --backup FECHA --yes", "Reemplazar todos los datos por un respaldo (saca uno de seguridad antes)"),
        ("admin [--admin-emails A,B] [--domains D,E]", "Ver o cambiar quién entra como ADMIN (correos) y los dominios permitidos; todos entran por LoginControl"),
        ("cert [status] | cert trust | cert renew --yes | cert help", "Certificado HTTPS; trust = confiar en la CA en este equipo (Windows)"),
        ("schedule-backup", "Programar el respaldo con BACKUP_START, BACKUP_EVERY_HOURS, BACKUP_TYPE y BACKUP_FULL_DAY de .env.prod"),
        ("ports | ports set --web N --api N [--db N|off] --yes", "Ver o elegir los puertos de pantallas, API y base de datos"),
        ("sandbox", "Modo desarrollo en este equipo (Ctrl+C para detener)"),
        ("sandbox seed [--count N] | sandbox data | sandbox clear --yes", "Cargar (100,000 de cada tipo por omisión), contar por tabla o borrar datos de prueba SBX en la BD de desarrollo"),
        ("sandbox urls", "URLs para entrar al sandbox como ADMIN y como USUARIO_GENERAL (simulador de LoginControl)"),
        ("ai status | ai install | ai test | ai disable", "Asistente IA por OmniRoute (proveedores externos)"),
        ("tecsito", "Hablar con Tecsito, el asistente, en esta terminal (Esc para salir)"),
        ("ai keys list|add P|remove P --code-stdin", "API keys de proveedores (con LoginControl conectado, solo ADMIN: código de Perfil > Generar código para la CLI; stdin: el código y, en add, la key; --model M si no es nvidia/gemini)"),
        ("mail setup | mail test <correo> | mail disable", "Avisos de tickets por correo (SMTP; Microsoft 365: smtp.office365.com:587 con SMTP AUTH)"),
        ("help", "Esta ayuda"),
    ];

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static int Run(string[] argv)
    {
        Ui.Json = argv.Contains("--json");
        var name = string.Join(' ', argv.TakeWhile(a => !a.StartsWith("--", StringComparison.Ordinal)));
        try
        {
            var args = CliArgs.Parse(argv);
            name = string.Join(' ', args.Words);
            if (args.Command == "help" || args.Has("help"))
            {
                PrintHelp();
                return Finish(name, ExitCodes.Ok, Help.Select(h => new { usage = $"tecnm {h.Usage}", description = h.Description }), null);
            }

            var root = Deployment.FindRoot() ?? throw new CliException(ExitCodes.NotReady, "ROOT_NOT_FOUND",
                "No encuentro database/docker-compose.prod.yml.", "Ejecuta tecnm dentro del repositorio o define TECNM_ROOT.");
            var deployment = new Deployment(root);

            if (args.Command == "menu")
            {
                if (Ui.Json) throw CliException.Usage("El menú es para personas: no admite --json.");
                NoMoreWords(args, 1);
                return Menu.Run(deployment);
            }

            var result = Dispatch(args, deployment);
            return Finish(name, result.Ok ? ExitCodes.Ok : ExitCodes.Failed, result.Data,
                result.Ok ? null : new CliError(result.FailCode, Ui.LastError ?? "La operación falló.", null));
        }
        catch (CliException ex)
        {
            if (!Ui.Json)
            {
                Ui.Error(ex.Message);
                if (ex.Hint is not null) Ui.Info($"  → {ex.Hint}");
            }
            return Finish(name, ex.ExitCode, null, new CliError(ex.Code, ex.Message, ex.Hint));
        }
    }

    private static CommandResult Dispatch(CliArgs args, Deployment d)
    {
        switch (args.Command)
        {
            case "status":
                NoMoreWords(args, 1);
                var status = d.GetStatus();
                if (!Ui.Json) d.Status(status);
                return new CommandResult(status.Healthy, status, status.DockerAvailable ? "UNHEALTHY" : "DOCKER_UNAVAILABLE");
            case "start": NoMoreWords(args, 1); return new CommandResult(d.Start());
            case "stop": NoMoreWords(args, 1); return new CommandResult(d.Stop());
            case "restart": NoMoreWords(args, 1); return new CommandResult(d.Restart());
            case "logs":
                NoMoreWords(args, 1);
                var tail = args.Get("tail") is { } t ? (int.TryParse(t, out var n) && n is > 0 and <= 10_000 ? n
                    : throw CliException.Usage("--tail: un número de 1 a 10000.")) : 80;
                return new CommandResult(d.Logs(tail));
            case "install": NoMoreWords(args, 1); return new CommandResult(d.Install(args.Get("host"), args.Get("admin-emails"), args.Get("domains")));
            case "update":
                NoMoreWords(args, 1);
                RequireYes(args, "Actualizar respalda, reconstruye las imágenes y reinicia el sistema.");
                return new CommandResult(d.Update());
            case "backup" when args.Sub == "list":
                NoMoreWords(args, 2);
                var stamps = d.BackupStamps();
                if (stamps.Count == 0) Ui.Warn("No hay respaldos en database/backups/.");
                foreach (var stamp in stamps) Ui.Info(stamp);
                return new CommandResult(true, stamps);
            case "backup":
                NoMoreWords(args, 1);
                BackupKind? kind = args.Get("tipo") switch
                {
                    null => null,
                    "completo" => BackupKind.Completo,
                    "diferencial" => BackupKind.Diferencial,
                    _ => throw CliException.Usage("--tipo: completo o diferencial."),
                };
                return new CommandResult(d.Backup(kind: kind));
            case "restore":
                NoMoreWords(args, 1);
                var chosen = args.Require("backup", "fecha del respaldo; consúltalas con tecnm backup list");
                RequireYes(args, $"Restaurar reemplaza TODOS los datos actuales por los del respaldo {chosen}.");
                return new CommandResult(d.Restore(chosen));
            case "admin":
                NoMoreWords(args, 1);
                if (args.Get("admin-emails") is null && args.Get("domains") is null)
                {
                    var (admins, domains) = d.ShowAccess();
                    return new CommandResult(true, new { admins, domains });
                }
                return new CommandResult(d.SetAccess(args.Get("admin-emails"), args.Get("domains")));
            case "cert":
                NoMoreWords(args, 2);
                switch (args.Sub ?? "status")
                {
                    case "status":
                        var cert = d.CertificateStatus();
                        return new CommandResult(cert is not null, cert, "NO_CERTIFICATE");
                    case "renew":
                        RequireYes(args, "Regenerar el certificado reinicia la pantalla web unos segundos.");
                        return new CommandResult(d.RenewCertificate());
                    case "trust": return new CommandResult(d.TrustCertificate());
                    case "help":
                        d.CertificateHelp();
                        d.CustomCertificateHelp();
                        return new CommandResult(true);
                }
                throw CliException.Usage($"cert {args.Sub}: usa cert status, cert trust, cert renew --yes o cert help.");
            case "ports":
                NoMoreWords(args, 2);
                if (args.Sub is null) { var shown = d.ShowPorts(); return new CommandResult(true, shown); }
                if (args.Sub != "set") throw CliException.Usage("ports: usa ports o ports set --web N --api N [--db N|off] --yes.");
                RequireYes(args, "Cambiar puertos reconstruye las pantallas y reinicia web y api.");
                var now = d.Ports;
                return new CommandResult(d.SetPorts(new PortSet(
                    PortArg(args, "web") ?? now.Web, PortArg(args, "api") ?? now.Api,
                    args.Get("db") is "off" ? null : PortArg(args, "db") ?? now.Db)));
            case "schedule-backup": NoMoreWords(args, 1); return new CommandResult(d.ScheduleBackup());
            case "sandbox":
                NoMoreWords(args, 2);
                switch (args.Sub)
                {
                    case null: return new CommandResult(Sandbox.Run(d));
                    case "seed":
                        var count = args.Get("count") is { } c ? (int.TryParse(c, out var seedN) ? seedN : throw CliException.Usage("--count: un número.")) : SandboxData.DefaultCount;
                        return new CommandResult(SandboxData.Seed(count), new { total = SandboxData.Count() });
                    case "data":
                        var tables = SandboxData.Summary();
                        return new CommandResult(tables is not null, tables);
                    case "urls":
                        if (SandboxSetup.Prepare(d) is not { } devEnv) return new CommandResult(false);
                        SandboxSetup.PrintLaunchUrls(devEnv);
                        return new CommandResult(true);
                    case "clear":
                        RequireYes(args, "Borra todos los datos de prueba (SBX) de la BD de desarrollo.");
                        return new CommandResult(SandboxData.Clear(), new { total = SandboxData.Count() });
                }
                throw CliException.Usage("sandbox: usa sandbox, sandbox seed [--count N], sandbox data, sandbox clear --yes o sandbox urls.");
            case "tecsito":
                NoMoreWords(args, 1);
                // Con Ctrl+C también se sale ordenadamente (cierra la sesión).
                using (new Tui.OperationScope()) return new CommandResult(d.Tecsito());
            case "ai" when args.Sub == "keys": return AiKeys(args, d);
            case "ai":
                NoMoreWords(args, 2);
                switch (args.Sub)
                {
                    case "status": var ai = d.AiStatus(); return new CommandResult(ai.Healthy || !ai.Enabled, ai, "AI_UNHEALTHY");
                    case "install": return new CommandResult(d.AiInstall());
                    case "test": return new CommandResult(d.AiTest());
                    case "disable": return new CommandResult(d.AiDisable());
                }
                throw CliException.Usage("ai: usa ai status, ai install, ai test o ai disable.");
            case "mail":
                switch (args.Sub)
                {
                    case "setup": NoMoreWords(args, 2); return new CommandResult(d.MailSetup());
                    case "test" when args.Words.Count == 3: return new CommandResult(d.MailTest(args.Words[2]));
                    case "disable": NoMoreWords(args, 2); return new CommandResult(d.MailDisable());
                }
                throw CliException.Usage("mail: usa mail setup, mail test <correo> o mail disable.");
        }
        throw CliException.Usage($"Comando desconocido: {args.Command}.");
    }

    private static CommandResult AiKeys(CliArgs args, Deployment d)
    {
        var action = args.Words.Count > 2 ? args.Words[2] : throw CliException.Usage("ai keys: usa list, add <proveedor> o remove <proveedor>.");
        NoMoreWords(args, action == "list" ? 3 : 4);
        // Sin LoginControl nadie puede generar el código: no se exige.
        if (d.CentralConfigured && !args.Has("code-stdin")) throw CliException.Usage("Falta --code-stdin: el código se lee de la entrada. Genéralo en el sistema: Perfil > Generar código para la CLI.");
        string Line(string prompt) => Console.IsInputRedirected ? (Console.In.ReadLine() ?? "").TrimEnd('\r') : Ui.Secret(prompt);
        if (args.Has("code-stdin") && Line("Código para la CLI") is var code && d.CentralConfigured && !d.RedeemCliCode(code))
            throw new CliException(ExitCodes.Failed, "ADMIN_REQUIRED", "Código incorrecto, usado o vencido.", $"Entra al inventario con LoginControl, ve a Perfil > Generar código para la CLI ({d.WebUrl}/profile).");

        string Provider() => args.Words.Count > 3 ? args.Words[3] : throw CliException.Usage($"ai keys {action}: falta el proveedor.");
        switch (action)
        {
            case "list": var keys = d.AiKeysList(); return new CommandResult(keys is not null, keys?.Select(k => new { k.Provider, k.Name, k.Active, key = k.MaskedKey }));
            case "add": return new CommandResult(d.AiKeyAdd(Provider(), Line($"API key de {Provider()}"), args.Get("model")));
            case "remove": return new CommandResult(d.AiKeyRemove(Provider()));
        }
        throw CliException.Usage("ai keys: usa list, add <proveedor> o remove <proveedor>.");
    }

    private static int? PortArg(CliArgs args, string name) => args.Get(name) is not { } v ? null
        : int.TryParse(v, out var n) ? n : throw CliException.Usage($"--{name}: un número de puerto.");

    private static void NoMoreWords(CliArgs args, int allowed)
    {
        if (args.Words.Count > allowed)
            throw CliException.Usage($"Sobra «{args.Words[allowed]}» en «tecnm {string.Join(' ', args.Words)}».");
    }

    private static void RequireYes(CliArgs args, string what)
    {
        if (!args.Has("yes")) throw CliException.NeedsYes(what);
    }

    private static void PrintHelp()
    {
        if (Ui.Json) return;
        Ui.Info("tecnm: administración del sistema de inventario (producción).\n");
        foreach (var (usage, description) in Help) Ui.Info($"  tecnm {usage}\n      {description}");
        Ui.Info("\nOpciones generales: --json (un objeto JSON en stdout) · --yes (confirma operaciones que reemplazan o reinician)");
        Ui.Info("Códigos de salida: 0 bien · 1 falló · 2 uso incorrecto · 3 falta --yes · 4 falta un requisito (Docker, instalación)");
        Ui.Info("Los nombres de antes siguen sirviendo: respaldar, estado, iniciar, detener, ia instalar --desde …");
    }

    private static int Finish(string command, int exitCode, object? data, CliError? error)
    {
        if (Ui.Json)
            Console.WriteLine(JsonSerializer.Serialize(new CliOutput(command, exitCode == ExitCodes.Ok, exitCode, data, Ui.Messages, error), JsonOptions));
        return exitCode;
    }
}

internal sealed record CliError(string Code, string Message, string? Hint);

internal sealed record CliOutput(string Command, bool Ok, int ExitCode, object? Data, IReadOnlyList<CliMessage> Messages, CliError? Error);
