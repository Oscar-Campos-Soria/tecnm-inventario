namespace TecnmCli;

/// <summary>
/// Modo interactivo: panel de estado + menú con flechas. Solo pide datos y confirma; cada opción llama a la
/// misma operación de Deployment que su comando directo (que se muestra bajo el menú: "Sin menú: tecnm …").
/// </summary>
internal static class Menu
{
    // Mismas teclas que el menú anterior: quien ya lo usaba no tiene que aprender nada.
    private static readonly MenuItem[] Main =
    [
        new("1", "Iniciar", "Servicio", "start"),
        new("2", "Detener", "Servicio", "stop"),
        new("3", "Reiniciar", "Servicio", "restart"),
        new("4", "Estado y logs", "Servicio", "status   ·   tecnm logs"),
        new("6", "Respaldar ahora", "Respaldos", "backup"),
        new("7", "Restaurar un respaldo", "Respaldos", "restore --backup <fecha> --yes"),
        new("P", "Programar respaldo diario", "Respaldos", "schedule-backup"),
        new("9", "Instalar por primera vez", "Instalación", "install --host <ip>"),
        new("5", "Actualizar a la versión actual", "Instalación", "update --yes"),
        new("A", "Admin: ver claves y entrar al sistema", "Administrador", null),
        new("8", "Administradores y dominios de correo", "Instalación", "admin [--admin-emails A,B] [--domains D]"),
        new("O", "Puertos (web, API, base de datos)", "Instalación", "ports | ports set --web N --api N --db N --yes"),
        new("C", "Certificado HTTPS", "Instalación", "cert status | cert trust | cert renew --yes | cert help"),
        new("I", "Asistente IA", "Instalación", "ai status | ai install | ai test | ai disable"),
        new("S", "Sandbox (desarrollo en este equipo)", "Desarrollo", "sandbox"),
        new("?", "Ver todos los comandos", "Ayuda", "help"),
        new("0", "Salir", " ", null),
    ];

    public static int Run(Deployment d)
    {
        while (true)
        {
            // Una consulta por vuelta: el panel se redibuja con cada flecha y no debe volver a llamar a docker.
            var status = d.GetStatus();
            var key = Ui.Choose("¿Qué quieres hacer?", Main, () => Header(status));
            if (key is "0" or "") return ExitCodes.Ok;
            try
            {
                Execute(key, d);
            }
            catch (CliException ex)
            {
                Ui.Error(ex.Message);
                if (ex.Hint is not null) Ui.Info($"  → {ex.Hint}");
            }
            // Un archivo ocupado o un programa que no arranca no debe cerrar el menú.
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
            {
                Ui.Error(ex.Message);
            }
            Ui.Pause();
            if (Console.IsInputRedirected && Console.In.Peek() == -1) return ExitCodes.Ok;
        }
    }

    private static void Header(StatusInfo s)
    {
        var (state, color) = !s.DockerAvailable ? ("○ Docker no responde: inícialo", ConsoleColor.Red)
            : !s.Installed ? ("○ No instalado: elige 9) Instalar por primera vez", ConsoleColor.Yellow)
            : s.Healthy ? ($"● En línea   {s.WebUrl}", ConsoleColor.Green)
            : ($"○ Detenido o sin responder   {s.WebUrl}", ConsoleColor.Red);
        var cert = s.CertificateDaysLeft is { } days ? $"Certificado: {days} días" : "Certificado: no hay";
        var ai = s.AiEnabled ? (s.AiHealthy ? "IA: ● lista" : "IA: ○ sin responder") : "IA: apagada";
        Ui.Banner();
        Console.WriteLine();
        Ui.Panel(
        [
            (state, color),
            ($"{cert}   ·   Último respaldo: {s.LastBackup ?? "ninguno"}   ·   {ai}",
                s.CertificateDaysLeft is < 30 || s.LastBackup is null ? ConsoleColor.Yellow : ConsoleColor.Gray),
            .. s.Services.Select(v => v.Running ? ($"● {v.Name,-20} {v.Where}", ConsoleColor.Green) : ($"○ {v.Name,-20} apagado", ConsoleColor.DarkGray)),
            s.BackupScheduled ? ("Respaldo diario: ● programado (02:00)", ConsoleColor.Gray)
                : ("Respaldo diario: ○ NO programado: elige P", ConsoleColor.Yellow),
        ]);
    }

    private static void Execute(string key, Deployment d)
    {
        switch (key)
        {
            case "1": d.Start(); break;
            case "2": d.Stop(); break;
            case "3": d.Restart(); break;
            case "4":
                var status = d.GetStatus();
                d.Status(status);
                if (status.Installed && status.DockerAvailable) { Ui.Title("Últimos logs"); d.Logs(); }
                break;
            case "5":
                var commit = d.PendingCommit();
                if (Ui.Confirm($"Se respalda, se reconstruyen las imágenes con {commit ?? "el código actual"} y se reinicia. ¿Continuar?"))
                    d.Update();
                break;
            case "6": d.Backup(); break;
            case "7": Restore(d); break;
            case "8": Admins(d); break;
            case "A": AdminPanel(d); break;
            case "9":
                if (d.IsInstalled) Reinstall(d);
                else d.Install(Ui.Ask("IP o nombre con el que entrarán los usuarios (sin puerto)", Deployment.DefaultHost));
                break;
            case "C": Certificate(d); break;
            case "O": Ports(d); break;
            case "?": ShowCommands(); break;
            case "P": d.ScheduleBackup(); break;
            case "S": SandboxMenu(d); break;
            case "I": Ai(d); break;
            default: Ui.Warn("Opción no válida."); break;
        }
    }

    /// <summary>Opción 9 con .env.prod ya creado: repite o completa la instalación, pero con aviso y respaldo.</summary>
    private static void Reinstall(Deployment d)
    {
        Ui.Warn("El sistema ya está instalado. Tus datos y database/.env.prod se conservan.");
        if (!Ui.Confirm($"Se respalda, se reconstruye con {d.PendingCommit() ?? "el código actual"} y se reinicia. ¿Continuar?")) return;
        // Una instalación a medias puede no tener base que respaldar: se deja completar, pero solo si lo confirman.
        if (d.Backup() || Ui.Confirm("No se pudo respaldar (normal si la instalación quedó a medias). ¿Continuar SIN respaldo?")) d.Install(null);
    }

    private static void Restore(Deployment d)
    {
        var stamps = d.BackupStamps();
        if (stamps.Count == 0) { Ui.Warn("No hay respaldos en database/backups/."); return; }
        var items = stamps.Select((s, i) => new MenuItem((i + 1).ToString(), s, "Respaldos (el más nuevo arriba)", $"restore --backup {s} --yes"))
            .Append(new MenuItem("0", "Volver", " ")).ToList();
        var key = Ui.Choose("¿Cuál respaldo restaurar?", items);
        var chosen = items.FirstOrDefault(i => i.Key == key && key != "0");
        if (chosen is null) { Ui.Warn("Cancelado."); return; }

        Ui.Warn($"Se reemplazarán TODOS los datos actuales por los del respaldo {chosen.Label}.");
        if (Ui.Ask("Escribe RESTAURAR para confirmar") != "RESTAURAR") { Ui.Warn("Cancelado."); return; }
        d.Restore(chosen.Label);
    }

    private static void Admins(Deployment d)
    {
        d.ShowAccess();
        if (!Ui.Confirm("¿Cambiarlos?")) return;
        var emails = Ui.Ask("Correos de los administradores (separados por comas; vacío = no cambiar)");
        var domains = Ui.Ask("Dominios de correo permitidos (separados por comas; vacío = no cambiar)");
        d.SetAccess(emails.Length == 0 ? null : emails, domains.Length == 0 ? null : domains);
    }

    /// <summary>
    /// Sin LoginControl la sección abre directo (la primera vez se crea su contraseña); conectado, pide la contraseña.
    /// Si se conectó sin haberla creado, la crea un ADMIN con el código de su perfil.
    /// </summary>
    private static bool AdminPanelGate(Deployment d)
    {
        if (!d.HasAdminPassword)
        {
            if (d.CentralConfigured && !AdminGate(d)) return false;
            Ui.Title("Crea la contraseña de esta sección");
            Ui.Info($"Se pedirá aquí cuando LoginControl esté conectado. Mínimo {Deployment.MinAdminPassword} caracteres.");
            var password = Ui.Secret("Contraseña nueva");
            if (password.Length < Deployment.MinAdminPassword) { Ui.Error("Es muy corta."); return false; }
            if (Ui.Secret("Repítela") != password) { Ui.Error("No coinciden."); return false; }
            d.SetAdminPassword(password);
            Ui.Ok("Contraseña guardada.");
            return true;
        }
        if (!d.CentralConfigured) return true;

        Ui.Title("Solo administradores");
        for (var attempt = 1; attempt <= Deployment.CodeAttempts; attempt++)
        {
            if (d.CheckAdminPassword(Ui.Secret("Contraseña de la sección Admin"))) return true;
            Ui.Error($"Contraseña incorrecta ({attempt}/{Deployment.CodeAttempts}).");
        }
        Ui.Info($"¿La olvidaste? Borra la línea {Deployment.AdminPanelKey} de database/.env.prod y vuelve a entrar aquí.");
        return false;
    }

    private static void AdminPanel(Deployment d)
    {
        if (!d.IsInstalled) { Ui.Warn("Instala el sistema primero (opción 9)."); return; }
        if (!AdminPanelGate(d)) return;
        while (true)
        {
            MenuItem[] items =
            [
                new("1", "Ver toda la configuración y las claves", "Admin"),
                new("2", d.CentralConfigured ? "Abrir el sistema (entras con LoginControl)" : "Entrar al sistema como administrador", "Admin"),
                new("0", "Volver", " "),
            ];
            switch (Ui.Choose("Admin", items))
            {
                case "1": d.ShowConfiguration(); break;
                case "2": d.OpenAsLocalAdmin(); break;
                default: return;
            }
            Ui.Pause();
        }
    }

    private static void SandboxMenu(Deployment d)
    {
        MenuItem[] items =
        [
            new("1", "Iniciar el sandbox (BD, API y pantallas)", "Sandbox", "sandbox"),
            new("2", "Cargar datos de prueba (100,000 de cada tipo)", "Sandbox", "sandbox seed [--count N]"),
            new("5", "Ver cuántos datos hay por tabla", "Sandbox", "sandbox data"),
            new("3", "Borrar los datos de prueba", "Sandbox", "sandbox clear --yes"),
            new("4", "Ver las URLs de entrada (ADMIN y usuario general)", "Sandbox", "sandbox urls"),
            new("0", "Volver", " "),
        ];
        switch (Ui.Choose("Sandbox (desarrollo en este equipo)", items, () => Ui.Info($"\n  Activos de prueba cargados: {SandboxData.Count()}")))
        {
            case "1":
                if (Sandbox.IsRunning) SandboxRunning(d);
                else Sandbox.Run(d);
                break;
            case "2":
                if (int.TryParse(Ui.Ask("¿Cuántos?", SandboxData.DefaultCount.ToString()), out var n)) SandboxData.Seed(n);
                else Ui.Error("Escribe un número.");
                break;
            case "5": SandboxData.Summary(); break;
            case "4": if (SandboxSetup.Prepare(d) is { } env) SandboxSetup.PrintLaunchUrls(env); break;
            case "3":
                if (Ui.Confirm("Se borran todos los datos de prueba (SBX) de la BD de desarrollo. ¿Continuar?")) SandboxData.Clear();
                break;
        }
    }

    private static void SandboxRunning(Deployment d)
    {
        MenuItem[] items =
        [
            new("1", "Ver las URLs de entrada (ADMIN y usuario general)", "Sandbox", "sandbox urls"),
            new("0", "Volver", " "),
        ];
        if (Ui.Choose("Sandbox corriendo", items, () => Ui.Ok($"Sandbox corriendo en {Sandbox.WebUrl}")) == "1" && SandboxSetup.Prepare(d) is { } env)
            SandboxSetup.PrintLaunchUrls(env);
    }

    private static void Ports(Deployment d)
    {
        var now = d.ShowPorts();
        if (!Ui.Confirm("¿Cambiarlos?")) return;
        int Ask(string label, int current) => int.TryParse(Ui.Ask(label, current.ToString()), out var n) ? n : -1;
        var web = Ask("Puerto de las pantallas", now.Web);
        var api = Ask("Puerto de la API", now.Api);
        var dbText = Ui.Ask("Puerto de la base de datos en 127.0.0.1 (off = no publicar)", now.Db?.ToString() ?? "off");
        int? db = dbText == "off" ? null : int.TryParse(dbText, out var n) ? n : -1;
        if (Ui.Confirm("Se reconstruyen las pantallas y se reinician web y api. ¿Continuar?")) d.SetPorts(new PortSet(web, api, db));
    }

    private static void Certificate(Deployment d)
    {
        MenuItem[] items =
        [
            new("1", "Regenerar el del servidor (misma CA)", "Certificado HTTPS", "cert renew --yes"),
            new("2", "Cómo instalar el certificado raíz", "Certificado HTTPS", "cert help"),
            new("3", "Usar uno entregado por sistemas", "Certificado HTTPS", "cert help"),
            new("4", "Confiar en la CA en este equipo", "Certificado HTTPS", "cert trust"),
            new("0", "Volver", " "),
        ];
        switch (Ui.Choose("Certificado HTTPS", items, () => d.CertificateStatus()))
        {
            case "1":
                if (Ui.Confirm("Se reinicia la pantalla web unos segundos. ¿Continuar?")) d.RenewCertificate();
                break;
            case "2": d.CertificateHelp(); break;
            case "3": d.CustomCertificateHelp(); break;
            case "4": d.TrustCertificate(); break;
        }
    }

    private static void Ai(Deployment d)
    {
        var line = d.IsInstalled ? d.AiStatusLine() : "IA: instala el sistema primero";
        MenuItem[] items =
        [
            new("1", "Instalar / encender OmniRoute", "Asistente IA", "ai install"),
            new("2", "Estado y memoria", "Asistente IA", "ai status"),
            new("3", "Probar", "Asistente IA", "ai test"),
            new("4", "Apagar (conserva claves y combos)", "Asistente IA", "ai disable"),
            new("5", "Claves API de proveedores", "Asistente IA", "ai keys list | add <proveedor> | remove <proveedor>"),
            new("0", "Volver", " "),
        ];
        switch (Ui.Choose("Asistente IA (carga masiva y Pregúntale)", items, () => Ui.Info($"\n  {line}")))
        {
            case "1": d.AiInstall(askKeys: true); break;
            case "2": d.AiStatus(); break;
            case "3": d.AiTest(); break;
            case "4": d.AiDisable(); break;
            case "5": AiKeys(d); break;
        }
    }

    /// <summary>Candado: código de un solo uso que un ADMIN genera en su perfil (3 intentos).</summary>
    private static bool AdminGate(Deployment d)
    {
        Ui.Title("Solo administradores");
        Ui.Info("Entra al inventario con LoginControl, abre Perfil > Generar código para la CLI y escribe el código aquí.");
        Ui.Info($"  {d.WebUrl}/profile");
        for (var attempt = 1; attempt <= Deployment.CodeAttempts; attempt++)
        {
            if (d.RedeemCliCode(Ui.Secret("Código para la CLI"))) { Ui.Ok("Acceso concedido."); return true; }
            Ui.Error($"Código incorrecto, usado o vencido ({attempt}/{Deployment.CodeAttempts}).");
        }
        return false;
    }

    private static void AiKeys(Deployment d)
    {
        // Sin LoginControl nadie puede entrar a generar un código: no se pide nada.
        if (d.CentralConfigured && !AdminPanelGate(d)) return;
        while (true)
        {
            MenuItem[] items =
            [
                new("1", "Ver claves conectadas", "Claves API", "ai keys list"),
                new("2", "Agregar o cambiar una clave", "Claves API", "ai keys add <proveedor> [--model M]"),
                new("3", "Quitar una clave", "Claves API", "ai keys remove <proveedor>"),
                new("4", "Mostrar la clave de la API de IA (lupa)", "Claves API", null),
                new("0", "Volver", " "),
            ];
            var key = Ui.Choose("Claves API de proveedores de IA", items);
            if (key is "0" or "") return;
            switch (key)
            {
                case "1": d.AiKeysList(); break;
                case "2":
                    var provider = Ui.Ask("Proveedor (nvidia, gemini, openai, mistral…)").Trim().ToLowerInvariant();
                    if (provider.Length == 0) break;
                    if (Deployment.ProviderProblem(provider) is { } problem) { Ui.Warn(problem); break; }
                    var apiKey = Ui.Secret($"API key de {provider}");
                    var model = Deployment.HasDefaultModel(provider) ? null : Ui.Ask($"Modelo de {provider} (p. ej. gpt-4o-mini)");
                    d.AiKeyAdd(provider, apiKey, model);
                    break;
                case "3":
                    var rm = Ui.Ask("Proveedor a quitar").Trim().ToLowerInvariant();
                    if (rm.Length > 0 && Ui.Confirm($"¿Quitar la clave de {rm}?")) d.AiKeyRemove(rm);
                    break;
                case "4":
                    Ui.Info(d.AiGatewayKey() is { } shown ? $"IA_API_KEY: {shown}" : "No hay IA_API_KEY: corre ai install.");
                    Ui.Info("Las claves de los proveedores no se pueden mostrar: OmniRoute solo las guarda cifradas (solo prefijo).");
                    break;
            }
            Ui.Pause();
        }
    }

    private static void ShowCommands()
    {
        Ui.Title("Comandos de tecnm (sin menú)");
        foreach (var (usage, description) in Commands.Help) Ui.Info($"  tecnm {usage}\n      {description}");
        Ui.Info("\nOpciones: --json (salida JSON) · --yes (confirma) · sin argumentos abre este menú.");
    }
}
