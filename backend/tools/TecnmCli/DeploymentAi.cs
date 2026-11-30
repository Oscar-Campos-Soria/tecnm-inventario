using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace TecnmCli;

/// <summary>
/// Asistente IA: OmniRoute en el contenedor "omniroute" (perfil "ia") reparte entre proveedores externos.
/// Panel solo en 127.0.0.1:20128 del servidor; claves de proveedores y combos viven en su volumen.
/// </summary>
internal sealed partial class Deployment
{
    public string AiStatusLine() => AiGateway.Enabled(Env) ? (AiHealthy() ? "IA: ● lista" : "IA: ○ sin responder") : "IA: apagada";

    /// <param name="askKeys">API keys de los proveedores: TECNM_NVIDIA_API_KEY / TECNM_GEMINI_API_KEY, si no
    /// NVIDIA_API_KEY / GEMINI_API_KEY de .env.prod; si faltan, el menú las pide sin mostrarlas (el comando directo nunca pregunta).</param>
    public bool AiInstall(bool askKeys = false)
    {
        Ui.Title("Instalar asistente IA (OmniRoute)");
        Ready();
        var env = AiGateway.WithSecrets(File.ReadAllText(EnvFile));
        env = ProdEnv.Set(env, "COMPOSE_PROFILES", AiGateway.Profile);
        if (string.IsNullOrEmpty(ProdEnv.Parse(env).GetValueOrDefault("IA_MODEL"))) env = ProdEnv.Set(env, "IA_MODEL", AiGateway.DefaultModel);
        Certificates.WriteSecret(EnvFile, env);

        if (Shell.Stream("docker", Compose("up", "-d", AiGateway.Service)) != 0) return false;
        Ui.Progress("Esperando a OmniRoute");
        var up = false;
        for (var i = 0; i < 60 && !(up = AiHealthy()); i++)
        {
            Ui.Progress(".");
            Thread.Sleep(2000);
        }
        Ui.Progress("\n");
        if (!up) { Ui.Error("OmniRoute no respondió en 2 minutos. Revisa: docker compose logs omniroute"); return false; }

        var key = PrepareGateway(askKeys, out var providers);
        if (key is null) return false;
        if (key.Length > 0)
        {
            Certificates.WriteSecret(EnvFile, ProdEnv.Set(File.ReadAllText(EnvFile), "IA_API_KEY", key));
            Ui.Ok("Clave de la API creada en OmniRoute (sin caché de respuestas) y guardada en database/.env.prod.");
        }
        // La API lee IA_API_KEY e IA_MODEL al arrancar.
        if (Shell.Stream("docker", Compose("up", "-d", "api")) != 0) return false;
        Ui.Ok("OmniRoute encendido; solo la API le habla por la red interna.");
        if (providers == 0) { PanelHelp(); return true; }
        return AiTest();
    }

    /// <summary>
    /// Entra al panel con OMNIROUTE_PASSWORD: crea el combo recomendado si falta, da de alta los proveedores con clave
    /// y crea la clave de la API si falta. Devuelve la clave nueva, "" si ya había una, o null si algo falló.
    /// <paramref name="providers"/>: proveedores conectados al terminar.
    /// </summary>
    private string? PrepareGateway(bool askKeys, out int providers)
    {
        providers = 0;
        try
        {
            using var http = new HttpClient(new HttpClientHandler { CookieContainer = new CookieContainer() })
                { BaseAddress = new Uri(AiGateway.LocalUrl), Timeout = TimeSpan.FromSeconds(30) };
            var login = http.PostAsJsonAsync("api/auth/login", new { password = Env["OMNIROUTE_PASSWORD"] }).GetAwaiter().GetResult();
            if (!login.IsSuccessStatusCode) { Ui.Error($"El panel de OmniRoute rechazó la contraseña ({(int)login.StatusCode})."); return null; }

            var model = Env.GetValueOrDefault("IA_MODEL", AiGateway.DefaultModel);
            var combos = http.GetFromJsonAsync<JsonNode>("api/combos").GetAwaiter().GetResult();
            if (combos?["combos"]?.AsArray().All(c => c?["name"]?.GetValue<string>() != model) ?? true)
            {
                var combo = http.PostAsJsonAsync("api/combos", new { name = model, strategy = "priority", models = AiGateway.DefaultComboModels })
                    .GetAwaiter().GetResult();
                if (combo.IsSuccessStatusCode) Ui.Ok($"Combo {model} creado: {string.Join(" → ", AiGateway.DefaultComboModels)}.");
                else Ui.Warn($"No se pudo crear el combo {model} ({(int)combo.StatusCode}); créalo en el panel.");
            }

            var connected = (http.GetFromJsonAsync<JsonNode>("api/providers").GetAwaiter().GetResult()?["connections"]?.AsArray() ?? [])
                .Select(c => c?["provider"]?.GetValue<string>()).ToHashSet();
            foreach (var (provider, name, site) in new[] { ("nvidia", "NVIDIA", "build.nvidia.com"), ("gemini", "GEMINI", "aistudio.google.com") })
            {
                if (connected.Contains(provider)) { Ui.Ok($"{name}: ya conectado."); continue; }
                // Orden: variable de entorno, luego .env.prod (NVIDIA_API_KEY / GEMINI_API_KEY, no se versiona),
                // y solo desde el menú se pregunta.
                var apiKey = Environment.GetEnvironmentVariable($"TECNM_{name}_API_KEY") is { Length: > 0 } fromProcess ? fromProcess
                    : Env.GetValueOrDefault($"{name}_API_KEY") is { Length: > 0 } fromEnvFile ? fromEnvFile
                    : askKeys ? Ui.Secret($"API key de {name} ({site}; Enter para omitir)") : "";
                if (apiKey.Trim().Length == 0) { Ui.Info($"{name}: sin clave, se omite."); continue; }
                var added = http.PostAsJsonAsync("api/providers", new { provider, name = $"tecnm-{provider}", apiKey = apiKey.Trim() })
                    .GetAwaiter().GetResult();
                if (added.IsSuccessStatusCode) { connected.Add(provider); Ui.Ok($"{name}: conectado."); }
                else Ui.Warn($"{name}: OmniRoute rechazó la clave ({(int)added.StatusCode}).");
            }
            providers = connected.Count(p => p is "nvidia" or "gemini");

            // Una IA_API_KEY que OmniRoute ya no reconoce (volumen nuevo o borrado) se reemplaza.
            if (Env.GetValueOrDefault("IA_API_KEY") is { Length: > 0 } current && KeyWorks(current)) return "";

            // bypass: sin caché de respuestas (guardaría preguntas y datos 30 min y fingiría latencias).
            var created = http.PostAsJsonAsync("api/keys", new { name = "tecnm-api", cacheDefaultMode = "bypass" }).GetAwaiter().GetResult();
            var body = created.Content.ReadFromJsonAsync<JsonNode>().GetAwaiter().GetResult();
            var key = (body?["key"] ?? body?["apiKey"])?.GetValue<string>();
            if (!created.IsSuccessStatusCode || string.IsNullOrEmpty(key)) { Ui.Error($"OmniRoute no creó la clave ({(int)created.StatusCode})."); return null; }
            return key;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            Ui.Error($"No se pudo preparar OmniRoute: {ex.Message}");
            return null;
        }
    }

    private void PanelHelp()
    {
        Ui.Info("""

            Falta al menos una API key de proveedor. Ponla en database/.env.prod (NVIDIA_API_KEY de build.nvidia.com,
            GEMINI_API_KEY de aistudio.google.com) y vuelve a correr tecnm ai install, o córrelo desde el menú (las pide). También se pueden capturar en el panel (http://127.0.0.1:20128 en el servidor,
            contraseña OMNIROUTE_PASSWORD de database/.env.prod).
            Antes de usar datos institucionales reales, revisa la política de datos de cada proveedor.
            """);
    }

    private static bool KeyWorks(string key)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", key);
            return http.GetAsync(AiGateway.LocalUrl + "/v1/models").GetAwaiter().GetResult().IsSuccessStatusCode;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return false;
        }
    }

    private bool AiHealthy()
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
            return http.GetAsync(AiGateway.LocalUrl + "/api/health").GetAwaiter().GetResult().IsSuccessStatusCode;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return false;
        }
    }

    public AiStatusInfo AiStatus()
    {
        Ui.Title("Asistente IA");
        RequireInstalled();
        var enabled = AiGateway.Enabled(Env);
        var healthy = enabled && AiHealthy();
        var keyConfigured = !string.IsNullOrEmpty(Env.GetValueOrDefault("IA_API_KEY"));
        var model = Env.GetValueOrDefault("IA_MODEL", AiGateway.DefaultModel);
        Ui.Info(enabled ? (healthy ? "IA: ● lista" : "IA: ○ sin responder") : "IA: apagada");
        Ui.Info($"Combo: {model} · clave de la API: {(keyConfigured ? "configurada" : "falta (tecnm ai install)")}");
        string? usage = null;
        var (code, id) = Shell.Capture("docker", Compose("ps", "-q", AiGateway.Service));
        if (code == 0 && id.Trim().Length > 0)
        {
            usage = Shell.Capture("docker", ["stats", "--no-stream", "--format", "Memoria: {{.MemUsage}}   CPU: {{.CPUPerc}}", id.Trim()]).Output.Trim();
            Ui.Info(usage);
        }
        return new AiStatusInfo(enabled, healthy, keyConfigured, model, usage);
    }

    /// <summary>Prueba real: una pregunta corta por el combo; dice qué modelo contestó y en cuánto.</summary>
    public bool AiTest()
    {
        Ui.Title("Prueba del asistente IA");
        RequireInstalled();
        if (!AiHealthy()) { Ui.Error("OmniRoute no responde. Instálalo o enciéndelo: tecnm ai install."); return false; }
        var key = Env.GetValueOrDefault("IA_API_KEY");
        if (string.IsNullOrEmpty(key)) { Ui.Error("Falta IA_API_KEY: corre tecnm ai install."); return false; }

        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", key);
            var watch = Stopwatch.StartNew();
            var response = http.PostAsJsonAsync(AiGateway.LocalUrl + "/v1/chat/completions", new
            {
                model = Env.GetValueOrDefault("IA_MODEL", AiGateway.DefaultModel),
                reasoning_effort = "none",
                max_tokens = 20,
                messages = new[] { new { role = "user", content = "Responde solo: listo" } },
            }).GetAwaiter().GetResult();
            watch.Stop();
            var body = response.Content.ReadFromJsonAsync<JsonNode>().GetAwaiter().GetResult();
            if (!response.IsSuccessStatusCode)
            {
                Ui.Error($"OmniRoute respondió {(int)response.StatusCode}: {body?["error"]?["message"]}");
                Ui.Info("¿Ya capturaste las claves de los proveedores en el panel? (tecnm ai install muestra los pasos)");
                return false;
            }
            Ui.Info(body?["choices"]?[0]?["message"]?["content"]?.GetValue<string>() ?? "");
            Ui.Ok($"Contestó {body?["model"]} en {watch.Elapsed.TotalSeconds:0.0} s.");
            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            Ui.Error($"La prueba falló: {ex.Message}");
            return false;
        }
    }

    public bool AiDisable()
    {
        Ui.Title("Apagar asistente IA");
        RequireInstalled();
        if (Shell.Stream("docker", Compose("rm", "-sf", AiGateway.Service)) != 0) { Ui.Error("docker no pudo quitar el contenedor omniroute."); return false; }
        Certificates.WriteSecret(EnvFile, ProdEnv.Set(File.ReadAllText(EnvFile), "COMPOSE_PROFILES", ""));
        Ui.Ok("Apagado. Claves y combos siguen en el volumen omniroute; tecnm ai install lo vuelve a encender.");
        return true;
    }
}

internal sealed record AiStatusInfo(bool Enabled, bool Healthy, bool KeyConfigured, string Model, string? Usage);
