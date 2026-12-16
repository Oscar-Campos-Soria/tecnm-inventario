using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TecnmInventario.Api.Common.Ai;
using TecnmInventario.Api.Common.Security;

namespace TecnmInventario.Api.Tests.Integration;

// Límite por persona de POST /api/assistant/ask y registro de uso (assistant_usage). HTTP + PostgreSQL real, IA simulada.
[Trait("Category", "Integration")]
public sealed class AssistantUsageIntegrationTests : MaintenanceTestBase
{
    public AssistantUsageIntegrationTests(PostgresContainerFixture fixture)
        : base(fixture) { }

    // Router "charla" con 40 tokens: la pregunta se responde sin llamar al ejecutor.
    private sealed class FakeAi : IAiClient
    {
        public Task<bool> IsAvailableAsync(CancellationToken ct) => Task.FromResult(true);

        public Task<JsonNode> CompleteJsonAsync(string system, string user, JsonObject schema, CancellationToken ct, int? maxTokens = null, Action<int>? onTokens = null)
        {
            onTokens?.Invoke(40);
            return Task.FromResult<JsonNode>(new JsonObject { ["tipo"] = "charla", ["respuesta"] = "¡Hola!" });
        }

        public Task<string> TranscribeAsync(byte[] image, string mimeType, CancellationToken ct) => throw new NotSupportedException();

        public Task<AiChatReply> ChatAsync(JsonArray messages, JsonArray? tools, CancellationToken ct, bool requireTool = false) => throw new NotSupportedException();
    }

    private static void FakeIa(IServiceCollection s, int limit = 30)
    {
        s.RemoveAll<IAiClient>();
        s.AddSingleton<IAiClient, FakeAi>();
        s.PostConfigure<RateLimitingOptions>(o => o.AssistantAskPermitLimit = limit);
    }

    [DockerFact]
    public async Task Pregunta_devuelve_tokens_con_router_y_registra_una_fila_sin_texto()
    {
        await using var env = await CreateEnvAsync(s => FakeIa(s));
        var (token, userId) = await env.CreateUserAsync("asi_ana", "USUARIO_GENERAL");

        var first = await env.PostAsync("/api/assistant/ask", new { question = "hola" }, token);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var body = JsonDocument.Parse(await first.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(40, body.GetProperty("tokens").GetInt32());
        Assert.False(body.GetProperty("fromCache").GetBoolean());

        // Misma primera pregunta: sale de caché, tokens 0, y también deja fila.
        var second = JsonDocument.Parse(await (await env.PostAsync("/api/assistant/ask", new { question = "hola" }, token)).Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(0, second.GetProperty("tokens").GetInt32());
        Assert.True(second.GetProperty("fromCache").GetBoolean());

        Assert.Equal(2, await env.Db.ScalarAsync<long>($"select count(*) from inventario.assistant_usage where user_id = {userId} and role_code = 'USUARIO_GENERAL'"));
        Assert.Equal(1, await env.Db.ScalarAsync<long>($"select count(*) from inventario.assistant_usage where user_id = {userId} and tokens = 40 and not from_cache and not had_error"));
        Assert.Equal(1, await env.Db.ScalarAsync<long>($"select count(*) from inventario.assistant_usage where user_id = {userId} and tokens = 0 and from_cache"));
    }

    [DockerFact]
    public async Task Limite_de_preguntas_es_por_persona_y_responde_429_en_espanol()
    {
        await using var env = await CreateEnvAsync(s => FakeIa(s, limit: 2));
        var (ana, _) = await env.CreateUserAsync("asi_lim_ana", "USUARIO_GENERAL");
        var (luis, _) = await env.CreateUserAsync("asi_lim_luis", "USUARIO_GENERAL");
        Task<HttpResponseMessage> Ask(string token) => env.PostAsync("/api/assistant/ask", new { question = "hola" }, token);

        Assert.Equal(HttpStatusCode.OK, (await Ask(ana)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Ask(ana)).StatusCode); // la de caché también cuenta
        var blocked = await Ask(ana);
        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.Contains("Llegaste al límite de 2 preguntas por hora", await blocked.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, (await Ask(luis)).StatusCode);
    }
}
