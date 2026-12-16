using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace TecnmInventario.Api.Common.Ai;

public sealed class AiOptions
{
    public const string SectionName = "Ia";

    /// <summary>Gateway OpenAI compatible (OmniRoute, servicio "omniroute"). Vacío = asistente apagado.</summary>
    public string BaseUrl { get; set; } = "";

    /// <summary>
    /// Clave del gateway (Bearer). No va en appsettings: user-secrets o IA_API_KEY en .env.prod.
    /// Acepta varias separadas por coma ("k1,k2"): las peticiones se reparten entre ellas y, si una responde 429/5xx
    /// o no contesta, se reintenta con la otra.
    /// </summary>
    public string ApiKey { get; set; } = "";

    /// <summary>Modelo o combo que se pide; el gateway decide el proveedor y lo cambia si uno falla.</summary>
    public string Model { get; set; } = "tecnm-asistente";

    /// <summary>
    /// Cómo elige capacidades el asistente: "llm" (router: una llamada corta con JSON antes de consultar),
    /// "prefiltro" (sin llamada extra: el modelo elige entre las 4 más parecidas al mensaje) o "ninguno" (todas las del rol).
    /// </summary>
    public string AssistantRouting { get; set; } = "llm";
}

/// <summary>Una herramienta que el modelo pidió ejecutar. Arguments es el JSON tal cual lo escribió el modelo.</summary>
public sealed record AiToolCall(string Id, string Name, string Arguments);

/// <summary>
/// Respuesta de un turno de conversación: texto final o herramientas por ejecutar.
/// Message es el mensaje del asistente tal cual, para agregarlo al historial antes de los resultados.
/// Truncated: se acabó max_tokens (el modelo entró en bucle); la respuesta no sirve.
/// Tokens: prompt + respuesta (usage del proveedor), para los logs.
/// Model: el modelo que de verdad atendió (campo "model" de la respuesta del gateway); null si no vino.
/// </summary>
public sealed record AiChatReply(string? Content, IReadOnlyList<AiToolCall> ToolCalls, JsonObject Message, bool Truncated = false, int Tokens = 0, string? Model = null);

/// <summary>IA por un gateway compatible con OpenAI (OmniRoute). Sin SDK: HttpClient.</summary>
public interface IAiClient
{
    /// <summary>¿Configurado y respondiendo? (cacheado 30 s).</summary>
    Task<bool> IsAvailableAsync(CancellationToken ct);

    /// <summary>Respuesta JSON forzada por <paramref name="schema"/> (response_format json_schema). onTokens recibe los tokens gastados (para sumarlos).</summary>
    Task<JsonNode> CompleteJsonAsync(string system, string user, JsonObject schema, CancellationToken ct, int? maxTokens = null, Action<int>? onTokens = null);

    /// <summary>Texto de una imagen (oficio escaneado, foto).</summary>
    Task<string> TranscribeAsync(byte[] image, string mimeType, CancellationToken ct);

    /// <summary>
    /// Un turno de conversación con herramientas (tool calling de OpenAI).
    /// <paramref name="messages"/> en formato OpenAI (system, user, assistant, tool); no se modifica.
    /// </summary>
    /// <summary>requireTool: el modelo debe llamar al menos una herramienta (tool_choice "required").</summary>
    Task<AiChatReply> ChatAsync(JsonArray messages, JsonArray? tools, CancellationToken ct, bool requireTool = false);
}

public sealed class AiClient : IAiClient
{
    private const string HealthCacheKey = "ia:health";
    private readonly HttpClient _http;
    private readonly IMemoryCache _cache;
    private readonly ILogger<AiClient> _logger;
    private readonly string _model;
    private readonly bool _configured;
    private readonly string[] _keys;
    // Compartido por todas las instancias (el cliente tipado es transitorio): un solo turno de reparto.
    private static int _nextKey;

    public AiClient(HttpClient http, IOptions<AiOptions> options, IMemoryCache cache, ILogger<AiClient> logger)
    {
        _http = http;
        _cache = cache;
        _logger = logger;
        _model = options.Value.Model;
        _configured = Uri.TryCreate(options.Value.BaseUrl, UriKind.Absolute, out var baseUri);
        if (_configured) _http.BaseAddress = baseUri;
        _keys = ParseKeys(options.Value.ApiKey);
    }

    /// <summary>"k1, k2" -> ["k1","k2"]. Nunca se registran las claves.</summary>
    public static string[] ParseKeys(string? raw) =>
        (raw ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct().ToArray();

    /// <summary>
    /// Envía con round-robin atómico entre las claves; ante 429, 5xx o timeout reintenta con la siguiente.
    /// shortcut: sin "enfriamiento" de la clave caída; cada petición vuelve a intentar en orden. Añadirlo si 429 es frecuente.
    /// </summary>
    private async Task<HttpResponseMessage> SendKeyedAsync(Func<HttpRequestMessage> build, CancellationToken ct)
    {
        var count = Math.Max(_keys.Length, 1);
        var start = (int)((uint)Interlocked.Increment(ref _nextKey) % (uint)count);
        for (var attempt = 0; ; attempt++)
        {
            var index = (start + attempt) % count;
            var last = attempt == count - 1;
            using var request = build();
            if (_keys.Length > 0) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _keys[index]);
            try
            {
                var response = await _http.SendAsync(request, ct);
                var status = (int)response.StatusCode;
                if (last || (status != 429 && status < 500)) return response;
                response.Dispose();
                _logger.LogWarning("IA: la clave #{Key} recibió {Status}; se reintenta con otra", index + 1, status);
            }
            catch (Exception ex) when (!last && !ct.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException)
            {
                _logger.LogWarning("IA: la clave #{Key} falló ({Error}); se reintenta con otra", index + 1, ex.GetType().Name);
            }
        }
    }

    public async Task<bool> IsAvailableAsync(CancellationToken ct)
    {
        if (!_configured) return false;
        if (_cache.TryGetValue(HealthCacheKey, out bool cached)) return cached;
        bool healthy;
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(3));
            // Estándar OpenAI: responde solo si el gateway está arriba y acepta la clave.
            using var response = await SendKeyedAsync(() => new HttpRequestMessage(HttpMethod.Get, "v1/models"), timeout.Token);
            healthy = response.IsSuccessStatusCode;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            healthy = false;
        }
        _cache.Set(HealthCacheKey, healthy, TimeSpan.FromSeconds(30));
        return healthy;
    }

    public async Task<JsonNode> CompleteJsonAsync(string system, string user, JsonObject schema, CancellationToken ct, int? maxTokens = null, Action<int>? onTokens = null)
    {
        var body = new JsonObject
        {
            ["messages"] = new JsonArray(
                new JsonObject { ["role"] = "system", ["content"] = system },
                new JsonObject { ["role"] = "user", ["content"] = user }),
            ["response_format"] = new JsonObject
            {
                ["type"] = "json_schema",
                // Copia: un JsonNode solo puede tener un padre y el esquema se reusa en cada bloque.
                // "name" es obligatorio en OpenAI (NVIDIA responde 400 sin él).
                ["json_schema"] = new JsonObject { ["name"] = "respuesta", ["schema"] = schema.DeepClone() },
            },
            ["temperature"] = 0,
        };
        if (maxTokens is { } max) body["max_tokens"] = max;
        var sent = await SendAsync(body, ct);
        onTokens?.Invoke(sent.Tokens);
        var content = sent.Message["content"]?.GetValue<string>()
            ?? throw new AiUnavailableException("Respuesta inesperada del asistente IA.");
        try
        {
            return JsonNode.Parse(content) ?? throw new AiUnavailableException("La IA devolvió una respuesta vacía.");
        }
        catch (JsonException)
        {
            // Con esquema esto solo pasa si se cortó por longitud (bloque demasiado grande).
            throw new AiUnavailableException("La IA devolvió una respuesta incompleta.");
        }
    }

    public async Task<string> TranscribeAsync(byte[] image, string mimeType, CancellationToken ct)
    {
        var body = new JsonObject
        {
            ["messages"] = new JsonArray(new JsonObject
            {
                ["role"] = "user",
                ["content"] = new JsonArray(
                    new JsonObject
                    {
                        ["type"] = "image_url",
                        ["image_url"] = new JsonObject { ["url"] = $"data:{mimeType};base64,{Convert.ToBase64String(image)}" },
                    },
                    new JsonObject
                    {
                        ["type"] = "text",
                        ["text"] = "Transcribe exactamente todo el texto de este documento, línea por línea, sin agregar nada.",
                    }),
            }),
            ["temperature"] = 0,
        };
        return (await SendAsync(body, ct)).Message["content"]?.GetValue<string>()
            ?? throw new AiUnavailableException("Respuesta inesperada del asistente IA.");
    }

    public const int MaxChatTokens = 800;

    public async Task<AiChatReply> ChatAsync(JsonArray messages, JsonArray? tools, CancellationToken ct, bool requireTool = false)
    {
        var body = new JsonObject
        {
            ["messages"] = messages.DeepClone(),
            ["temperature"] = 0,
            // Tope por turno: un modelo en bucle no se come la cuota ni el contexto.
            ["max_tokens"] = MaxChatTokens,
        };
        if (tools is { Count: > 0 })
        {
            body["tools"] = tools.DeepClone();
            if (requireTool) body["tool_choice"] = "required";
        }

        var (message, truncated, tokens, model) = await SendAsync(body, ct);
        var calls = (message["tool_calls"] as JsonArray ?? [])
            .OfType<JsonObject>()
            .Select(c => new AiToolCall(
                c["id"]?.GetValue<string>() ?? Guid.NewGuid().ToString("N"),
                c["function"]?["name"]?.GetValue<string>() ?? "",
                c["function"]?["arguments"]?.GetValue<string>() ?? "{}"))
            .ToList();
        var content = message["content"]?.GetValue<string>();
        return new AiChatReply(string.IsNullOrWhiteSpace(content) ? null : content, calls, message, truncated, tokens, model);
    }

    /// <summary>POST a chat/completions; devuelve el mensaje del asistente (choices[0].message).</summary>
    private async Task<(JsonObject Message, bool Truncated, int Tokens, string? Model)> SendAsync(JsonObject body, CancellationToken ct)
    {
        if (!_configured) throw new AiUnavailableException("El asistente IA no está configurado.");
        body["model"] = _model;
        // Sin razonamiento: los modelos que "piensan" gastan los tokens en eso y el JSON sale vacío (medido en F0).
        body["reasoning_effort"] = "none";
        HttpResponseMessage response;
        try
        {
            response = await SendKeyedAsync(() => new HttpRequestMessage(HttpMethod.Post, "v1/chat/completions") { Content = JsonContent.Create(body) }, ct);
        }
        catch (HttpRequestException)
        {
            _cache.Remove(HealthCacheKey);
            throw new AiUnavailableException("El asistente IA no responde.");
        }
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning("IA: el gateway respondió {Status}", (int)response.StatusCode);
            // OmniRoute responde esto cuando ninguna clave de proveedor está conectada: el modelo (combo) no existe.
            if ((await response.Content.ReadAsStringAsync(ct)).Contains("Unable to determine provider", StringComparison.Ordinal))
                throw new AiUnavailableException("El asistente IA no tiene ningún proveedor conectado. Pide al administrador que agregue su clave (tecnm > Asistente IA).");
            throw new AiUnavailableException($"El asistente IA respondió {(int)response.StatusCode}.");
        }

        var json = await response.Content.ReadFromJsonAsync<JsonNode>(ct);
        // Qué proveedor atendió de verdad (el combo puede cambiarlo): requisito para auditar a dónde van los datos.
        _logger.LogInformation("IA: atendió {Model}, {Tokens} tokens", json?["model"]?.GetValue<string>(), json?["usage"]?["total_tokens"]?.GetValue<int>());
        var choice = json?["choices"]?[0];
        return (choice?["message"] as JsonObject ?? throw new AiUnavailableException("Respuesta inesperada del asistente IA."),
            choice?["finish_reason"]?.GetValue<string>() == "length",
            json?["usage"]?["total_tokens"]?.GetValue<int>() ?? 0,
            json?["model"]?.GetValue<string>());
    }
}

public sealed class AiUnavailableException(string message) : Exception(message);
