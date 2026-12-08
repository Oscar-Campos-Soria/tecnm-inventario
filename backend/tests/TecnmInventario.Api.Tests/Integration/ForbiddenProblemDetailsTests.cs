using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace TecnmInventario.Api.Tests.Integration;

// ═══════════════════════════════════════════════════════════════════════════
// 403 de una política [Authorize(Policy = ...)]: ProblemDetails con el texto
// fijo de la regla 21 (igual que ForbiddenAccessException), sin revelar el
// permiso, el rol ni la política; el detalle va solo al log. Sin sesión, 401
// como siempre. HTTP (API real + PostgreSQL). Datos ficticios.
// ═══════════════════════════════════════════════════════════════════════════

[Trait("Category", "Integration")]
public sealed class ForbiddenProblemDetailsTests : MaintenanceTestBase
{
    private const string GenericForbidden = "No tienes permiso para realizar esta acción.";

    public ForbiddenProblemDetailsTests(PostgresContainerFixture fixture)
        : base(fixture) { }

    private static async Task AssertGenericForbiddenAsync(HttpResponseMessage response, params string[] mustNotContain)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var json = JsonDocument.Parse(body).RootElement;
        Assert.Equal(403, json.GetProperty("status").GetInt32());
        Assert.Equal(GenericForbidden, json.GetProperty("detail").GetString());
        foreach (var secret in mustNotContain)
        {
            Assert.DoesNotContain(secret, body, StringComparison.OrdinalIgnoreCase);
        }
    }

    [DockerFact]
    public async Task Escritura_ConPoliticaYSinPermiso_403ConDetailGenerico()
    {
        await using var env = await CreateEnvAsync();
        var (token, _) = await env.CreateUserAsync("fpd_responsable", "USUARIO_GENERAL");

        var response = await env.PostAsync("/api/maintenance/record", new
        {
            assetId = await env.InsertAssetAsync(),
            maintenanceTypeId = env.TypeId,
            performedAt = DateTime.UtcNow.AddDays(-1),
            description = "No debe crearse",
        }, token);

        await AssertGenericForbiddenAsync(response, "maintenance.manage", "USUARIO_GENERAL", "fpd_responsable", "policy", "política");
    }

    [DockerFact]
    public async Task Lectura_ConPoliticaYSinPermiso_403ConDetailGenerico()
    {
        await using var env = await CreateEnvAsync();
        var (token, _) = await env.CreateUserAsync("fpd_general", "USUARIO_GENERAL");

        var response = await env.SendAsync(HttpMethod.Get, "/api/users", null, token);

        await AssertGenericForbiddenAsync(response, "users.view", "USUARIO_GENERAL", "fpd_general");
    }

    [DockerFact]
    public async Task Forbidden_DejaElDetalleSoloEnElLog()
    {
        var logs = new ListLoggerProvider();
        await using var env = await CreateEnvAsync(services => services.AddSingleton<ILoggerProvider>(logs));
        var (token, _) = await env.CreateUserAsync("fpd_log", "USUARIO_GENERAL");

        var response = await env.SendAsync(HttpMethod.Get, "/api/users", null, token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains(logs.Entries, e => e.Level == LogLevel.Warning
                                           && e.Message.Contains("users.view", StringComparison.Ordinal)
                                           && e.Message.Contains("USUARIO_GENERAL", StringComparison.Ordinal));
    }

    [DockerFact]
    public async Task SinSesion_401_SinCambios()
    {
        await using var env = await CreateEnvAsync();

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/users");
        var response = await env.Client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.True(body.Length == 0, $"cuerpo inesperado en 401: {body}");
    }

    private sealed class ListLoggerProvider : ILoggerProvider
    {
        private readonly ConcurrentQueue<(LogLevel Level, string Message)> _entries = new();

        public IReadOnlyList<(LogLevel Level, string Message)> Entries => _entries.ToArray();

        public ILogger CreateLogger(string categoryName) => new ListLogger(this);

        public void Dispose() { }

        private sealed class ListLogger(ListLoggerProvider owner) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter)
                => owner._entries.Enqueue((logLevel, formatter(state, exception)));
        }
    }
}
