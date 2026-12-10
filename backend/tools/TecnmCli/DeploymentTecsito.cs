using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using TecnmCli.Tui;

namespace TecnmCli;

/// <summary>
/// Chat con Tecsito en la terminal. Usa los mismos endpoints que la pantalla, con la sesión del administrador local (opción E):
/// por eso, igual que ese acceso, deja de funcionar cuando LoginControl está conectado.
/// </summary>
internal sealed partial class Deployment
{
    public bool Tecsito()
    {
        RequireInstalled();
        if (!Ui.Interactive) throw CliException.Usage("El chat con Tecsito es para personas: necesita una terminal y no admite --json.");
        if (CentralConfigured)
        {
            Ui.Warn($"LoginControl ya está conectado: habla con Tecsito desde el sistema, con tu cuenta institucional ({WebUrl}).");
            return false;
        }
        if (!IsHealthy()) { Ui.Error("La API no responde: inicia el sistema (opción 1) y vuelve a intentarlo."); return false; }

        var api = new Uri($"https://{Host}:{Ports.Api}/api/");
        using var handler = Shell.TrustingHandler(CertDir);
        handler.CookieContainer = new CookieContainer();
        // El acceso local responde con una redirección a las pantallas: aquí solo interesan sus cookies.
        handler.AllowAutoRedirect = false;
        // La API corta a los 120 s; esto solo evita esperar para siempre.
        using var http = new HttpClient(handler) { BaseAddress = api, Timeout = TimeSpan.FromMinutes(3) };

        string? Csrf() => handler.CookieContainer.GetCookies(api)["tecnm_csrf"]?.Value;
        async Task<HttpResponseMessage> Post(string path, object? body, CancellationToken ct)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = body is null ? null : JsonContent.Create(body) };
            request.Headers.Add("X-CSRF-Token", Csrf());
            return await http.SendAsync(request, ct);
        }

        try
        {
            var enabled = ProgressDisplay.Busy("Despertando a Tecsito…", () =>
            {
                if (LocalAdminCode() is not { } code) return (bool?)null;
                using var login = http.GetAsync($"auth/local-admin?code={code}").GetAwaiter().GetResult();
                if (Csrf() is null) { Ui.Error("La API no aceptó el acceso local."); return null; }
                return http.GetFromJsonAsync<JsonNode>("assistant/status").GetAwaiter().GetResult()?["enabled"]?.GetValue<bool>() ?? false;
            });
            if (enabled is null) return false;
            if (enabled == false) { Ui.Error("Tecsito está apagado o sin proveedor: revisa la opción I (tecnm ai status)."); return false; }

            string? conversation = null;
            TecsitoChat.Show(async (question, ct) =>
            {
                var body = new { conversationId = conversation, question };
                var response = await Post("assistant/ask", body, ct);
                // La sesión dura una hora: se renueva y se repite la pregunta.
                if (response.StatusCode == HttpStatusCode.Unauthorized)
                {
                    response.Dispose();
                    (await Post("auth/refresh", null, ct)).Dispose();
                    response = await Post("assistant/ask", body, ct);
                }
                using (response)
                {
                    var json = ParseJson(await response.Content.ReadAsStringAsync(ct));
                    if (!response.IsSuccessStatusCode)
                        throw new InvalidOperationException(json?["detail"]?.ToString() ?? $"La API respondió {(int)response.StatusCode}.");
                    conversation = json?["conversationId"]?.ToString();
                    return TecsitoAnswer(json);
                }
            });
            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            Ui.Error($"No se pudo hablar con la API: {ex.Message}");
            return false;
        }
        finally
        {
            if (Csrf() is not null)
            {
                try { Post("auth/logout", null, CancellationToken.None).GetAwaiter().GetResult().Dispose(); }
                // Sin API no hay sesión que cerrar ahora; vence sola.
                catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { }
            }
        }
    }

    private static JsonNode? ParseJson(string text)
    {
        try { return JsonNode.Parse(text); }
        catch (JsonException) { return null; }
    }

    /// <summary>La respuesta con lo que se consultó de verdad. Los borradores se confirman en las pantallas: aquí no se crea nada.</summary>
    public static TecsitoReply TecsitoAnswer(JsonNode? json)
    {
        var steps = json?["steps"]?.AsArray() ?? [];
        var notes = steps.Select(s => s?["error"] is { } error ? $"No se pudo consultar: {error}" : $"Consulté: {s?["summary"]}").ToList();
        if (steps.Any(s => s?["error"] is null && s?["tool"]?.ToString() is "proponer_ticket" or "proponer_incidente"))
            notes.Add("Es solo un borrador: desde la terminal no se crea. Regístralo en las pantallas de Tickets o Incidentes.");
        return new TecsitoReply(json?["answer"]?.ToString() ?? "No hubo respuesta.", notes, json?["model"]?.ToString());
    }
}
