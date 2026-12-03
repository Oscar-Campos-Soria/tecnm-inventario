using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace TecnmCli;

/// <summary>
/// API keys de los proveedores de IA (cualquiera que OmniRoute soporte: nvidia, gemini, openai, mistral…).
/// Ver y cambiar claves exige ser administrador del sistema: <see cref="VerifyAdmin"/>.
/// OmniRoute solo devuelve las claves enmascaradas (prefijo + ****); la clave completa que se puede mostrar es
/// IA_API_KEY, la que la API usa para hablarle a OmniRoute.
/// </summary>
internal sealed partial class Deployment
{
    public const int AdminAttempts = 3;

    public static bool HasDefaultModel(string provider) => AiGateway.DefaultModelsFor(provider).Length > 0;

    [GeneratedRegex("^[a-z0-9][a-z0-9-]{1,40}$")]
    private static partial Regex ProviderPattern();

    // ------------------------------------------------------------ candado

    /// <summary>¿Es un administrador activo con esa contraseña? Mismo mensaje y mismo trabajo exista o no el usuario.</summary>
    public bool VerifyAdmin(string username, string password)
    {
        RequireInstalled();
        const string sql = """
            SET search_path TO inventario, public;
            SELECT u.password_hash FROM app_users u JOIN roles r ON r.role_id = u.role_id
            WHERE u.username = :'u' AND r.code = 'ADMIN' AND u.status = 'activo' AND NOT u.is_deleted;
            """;
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(sql));
        var (code, output) = Shell.Capture("docker", Psql("-t", "-A", "-v", $"u={username.Trim().ToLowerInvariant()}"), input);
        var hash = code == 0 ? output.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.StartsWith("$2")) : null;
        // Sin fila también se calcula un hash: no se nota por el tiempo si el usuario existe.
        return BCrypt.Net.BCrypt.Verify(password, hash ?? "$2a$11$Zrl0qZ0K8Uo0k0Zrl0qZ0Ou6c1H0w4mQ0sS1m5n3r1p0o9i8u7y6t5")
               && hash is not null;
    }

    // ------------------------------------------------------------ OmniRoute

    private HttpClient? OmniLogin()
    {
        RequireInstalled();
        if (!AiGateway.Enabled(Env) || !AiHealthy()) { Ui.Error("OmniRoute no está encendido: tecnm ai install."); return null; }
        var http = new HttpClient(new HttpClientHandler { CookieContainer = new CookieContainer() })
            { BaseAddress = new Uri(AiGateway.LocalUrl), Timeout = TimeSpan.FromSeconds(30) };
        var login = http.PostAsJsonAsync("api/auth/login", new { password = Env.GetValueOrDefault("OMNIROUTE_PASSWORD", "") }).GetAwaiter().GetResult();
        if (login.IsSuccessStatusCode) return http;
        Ui.Error($"El panel de OmniRoute rechazó la contraseña ({(int)login.StatusCode}).");
        http.Dispose();
        return null;
    }

    public sealed record ProviderKey(string Id, string Provider, string Name, bool Active, string MaskedKey);

    private static List<ProviderKey> ListProviders(HttpClient http) =>
        (http.GetFromJsonAsync<JsonNode>("api/providers").GetAwaiter().GetResult()?["connections"]?.AsArray() ?? [])
        .Select(c => new ProviderKey(c?["id"]?.GetValue<string>() ?? "", c?["provider"]?.GetValue<string>() ?? "",
            c?["name"]?.GetValue<string>() ?? "", c?["isActive"]?.GetValue<bool>() ?? false, c?["apiKey"]?.GetValue<string>() ?? ""))
        .ToList();

    /// <summary>Claves de proveedores conectadas (enmascaradas por OmniRoute). null si no se pudo consultar.</summary>
    public IReadOnlyList<ProviderKey>? AiKeysList()
    {
        Ui.Title("API keys de proveedores de IA");
        using var http = OmniLogin();
        if (http is null) return null;
        try
        {
            var keys = ListProviders(http);
            if (keys.Count == 0) Ui.Warn("No hay ninguna: agrega una con ai keys add <proveedor>.");
            foreach (var k in keys) Ui.Info($"  {(k.Active ? "●" : "○")} {k.Provider,-12} {k.Name,-18} {k.MaskedKey}");
            Ui.Info($"Clave de la API hacia OmniRoute (IA_API_KEY): {(string.IsNullOrEmpty(Env.GetValueOrDefault("IA_API_KEY")) ? "falta" : "configurada")}");
            return keys;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            Ui.Error($"No se pudo consultar OmniRoute: {ex.Message}");
            return null;
        }
    }

    /// <summary>La clave completa que .env.prod guarda para que la API hable con OmniRoute (solo tras el candado).</summary>
    public string? AiGatewayKey() => Env.GetValueOrDefault("IA_API_KEY") is { Length: > 0 } k ? k : null;

    /// <summary>Conecta (o reemplaza) la clave de un proveedor y mete su modelo al combo de la IA.</summary>
    public bool AiKeyAdd(string provider, string apiKey, string? model)
    {
        Ui.Title($"Agregar API key de {provider}");
        provider = provider.Trim().ToLowerInvariant();
        if (!ProviderPattern().IsMatch(provider)) throw CliException.Usage("Proveedor: minúsculas, números y guiones (p. ej. openai, gemini, nvidia, mistral).");
        if (apiKey.Trim().Length < 8) throw CliException.Usage("La API key está vacía o es demasiado corta.");
        using var http = OmniLogin();
        if (http is null) return false;
        try
        {
            return ConnectProvider(http, provider, apiKey, model);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            Ui.Error($"No se pudo hablar con OmniRoute: {ex.Message}");
            return false;
        }
    }

    /// <summary>Reemplaza la clave del proveedor en OmniRoute y mete su modelo al combo de la IA.</summary>
    private bool ConnectProvider(HttpClient http, string provider, string apiKey, string? model)
    {
        foreach (var old in ListProviders(http).Where(k => k.Provider == provider))
            http.DeleteAsync($"api/providers/{old.Id}").GetAwaiter().GetResult();
        var added = http.PostAsJsonAsync("api/providers", new { provider, name = $"tecnm-{provider}", apiKey = apiKey.Trim() }).GetAwaiter().GetResult();
        if (!added.IsSuccessStatusCode) { Ui.Error($"{provider}: OmniRoute rechazó la clave ({(int)added.StatusCode})."); return false; }
        Ui.Ok($"{provider}: clave guardada en OmniRoute (no queda en el repositorio ni en .env.prod).");

        var models = model is { Length: > 0 } ? [$"{provider}/{model.Trim()}"] : AiGateway.DefaultModelsFor(provider);
        if (models.Length == 0)
            Ui.Warn($"{provider}: sin modelo en el combo. Agrégalo con ai keys add {provider} --model <modelo> (p. ej. gpt-4o-mini).");
        else if (!EnsureComboModels(http, models)) return false;
        return true;
    }

    public bool AiKeyRemove(string provider)
    {
        Ui.Title($"Quitar API key de {provider}");
        provider = provider.Trim().ToLowerInvariant();
        using var http = OmniLogin();
        if (http is null) return false;
        try
        {
            var found = ListProviders(http).Where(k => k.Provider == provider).ToList();
            if (found.Count == 0) { Ui.Warn($"{provider}: no hay clave conectada."); return false; }
            foreach (var k in found) http.DeleteAsync($"api/providers/{k.Id}").GetAwaiter().GetResult();
            // Sus modelos salen del combo; si fueran todos, el combo queda como está y se avisa.
            var name = Env.GetValueOrDefault("IA_MODEL", AiGateway.DefaultModel);
            var (id, current) = FindCombo(http, name);
            var rest = current.Where(m => !m.StartsWith(provider + "/", StringComparison.Ordinal)).ToList();
            if (id is not null && rest.Count > 0 && rest.Count != current.Count)
                http.PutAsJsonAsync($"api/combos/{id}", new { models = rest }).GetAwaiter().GetResult();
            else if (id is not null && rest.Count == 0)
                Ui.Warn($"Era el único proveedor del combo {name}: la IA no responderá hasta que agregues otra clave.");
            Ui.Ok($"{provider}: clave eliminada de OmniRoute.");
            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            Ui.Error($"No se pudo hablar con OmniRoute: {ex.Message}");
            return false;
        }
    }

    private (string? Id, List<string> Models) FindCombo(HttpClient http, string name)
    {
        var combos = http.GetFromJsonAsync<JsonNode>("api/combos").GetAwaiter().GetResult()?["combos"]?.AsArray();
        var combo = combos?.FirstOrDefault(c => c?["name"]?.GetValue<string>() == name);
        var models = combo?["models"]?.AsArray().Select(m => m?["model"]?.GetValue<string>() ?? m?.GetValue<string>() ?? "")
            .Where(m => m.Length > 0).ToList() ?? [];
        return (combo?["id"]?.GetValue<string>(), models);
    }

    /// <summary>Crea el combo si falta o le suma los modelos que no tenga (mismo orden: los nuevos al final).</summary>
    private bool EnsureComboModels(HttpClient http, string[] wanted)
    {
        var name = Env.GetValueOrDefault("IA_MODEL", AiGateway.DefaultModel);
        var (id, current) = FindCombo(http, name);
        var all = current.Concat(wanted.Where(w => !current.Contains(w))).ToList();
        var response = id is null
            ? http.PostAsJsonAsync("api/combos", new { name, strategy = "priority", models = all }).GetAwaiter().GetResult()
            : all.Count == current.Count ? null : http.PutAsJsonAsync($"api/combos/{id}", new { models = all }).GetAwaiter().GetResult();
        if (response is { IsSuccessStatusCode: false })
        {
            Ui.Warn($"No se pudo actualizar el combo {name} ({(int)response.StatusCode}); revísalo en el panel.");
            return false;
        }
        Ui.Ok($"Combo {name}: {string.Join(" → ", all)}.");
        return true;
    }
}
