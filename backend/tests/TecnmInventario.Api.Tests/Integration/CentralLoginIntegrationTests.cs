using System.Data.Common;
using System.Net;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using TecnmInventario.Api.Core.Entities;
using TecnmInventario.Api.Data;
using TecnmInventario.Api.Features.Auth.CentralLogin;

namespace TecnmInventario.Api.Tests.Integration;

// ═══════════════════════════════════════════════════════════════════════════
// C2: login central (LoginControl) sobre la API real y PostgreSQL. El canje con
// LoginControl es falso (handler del HttpClient con nombre): devuelve la identidad
// que pida cada caso. Datos ficticios (dominio tecnm.test).
// ═══════════════════════════════════════════════════════════════════════════

[Trait("Category", "Integration")]
public sealed class CentralLoginIntegrationTests : PostgresTestBase
{
    private const string Domain = "tecnm.test";
    private const string Spa = "https://inv.test";
    private static readonly string Code = new('c', 64);
    private static readonly string Ticket = new('d', 64);

    public CentralLoginIntegrationTests(PostgresContainerFixture fixture)
        : base(fixture) { }

    private sealed class FakeExchange : HttpMessageHandler
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string? GoogleEmail { get; set; }
        public string? MicrosoftEmail { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = System.Text.Json.JsonSerializer.Serialize(new
            {
                user = new
                {
                    id = Id,
                    firstNames = "Persona",
                    paternalLastName = "Prueba",
                    maternalLastName = (string?)null,
                    googleEmail = GoogleEmail,
                    microsoftEmail = MicrosoftEmail,
                }
            });
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            });
        }
    }

    // Simula la carrera: justo antes de guardar el alta, otra transacción inserta
    // una cuenta con el mismo correo (23505 en el índice único de email).
    private sealed class RaceInterceptor(string connectionString, string email) : SaveChangesInterceptor
    {
        private bool _fired;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            var adding = eventData.Context!.ChangeTracker.Entries<AppUser>()
                .Any(e => e.State == EntityState.Added && e.Entity.Email == email);
            if (adding && !_fired)
            {
                _fired = true;
                await using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync(cancellationToken);
                await using var command = new NpgsqlCommand($"""
                    INSERT INTO inventario.app_users (username, email, password_hash, first_name, last_name, role_id, status)
                    SELECT 'carrera_ganadora', '{email}', 'x', 'Otra', 'Alta', role_id, 'activo'
                    FROM inventario.roles WHERE code = 'USUARIO_GENERAL'
                    """, connection);
                await command.ExecuteNonQueryAsync(cancellationToken);
            }

            return result;
        }
    }

    private sealed class Env : IAsyncDisposable
    {
        public required PostgresDatabase Db { get; init; }
        public required ApiFactory Factory { get; init; }
        public required HttpClient Client { get; init; }
        public required FakeExchange Central { get; init; }

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await Factory.DisposeAsync();
            await Db.DisposeAsync();
        }

        public Task<long> InsertUserAsync(string username, string email, string role, string status = "activo", bool deleted = false)
            => Db.ScalarAsync<long>($"""
                INSERT INTO inventario.app_users (username, email, password_hash, first_name, last_name, role_id, status, is_deleted, deleted_at)
                SELECT '{username}', '{email}', 'x', 'Usuario', 'Central', role_id, '{status}', {(deleted ? "true" : "false")}, {(deleted ? "now()" : "NULL")}
                FROM inventario.roles WHERE code = '{role}'
                RETURNING user_id
                """);

        public Task<long> LinksAsync() => Db.ScalarAsync<long>(
            $"SELECT count(*) FROM inventario.user_external_logins WHERE provider = '{CentralLoginHandler.Provider}'");

        public Task<long> UsersWithEmailAsync(string email) => Db.ScalarAsync<long>(
            $"SELECT count(*) FROM inventario.app_users WHERE lower(email) = '{email.ToLowerInvariant().Replace("'", "''")}'");

        /// <summary>Paso 1 (ticket) y paso 2 (code + state) como lo hace el navegador. Devuelve la redirección final.</summary>
        public async Task<(string Location, bool SessionCookie)> LoginAsync()
        {
            var step1 = await Client.GetAsync($"/api/auth/central?ticket={Ticket}");
            Assert.Equal(HttpStatusCode.Redirect, step1.StatusCode);
            var authorize = step1.Headers.Location!.ToString();
            var state = QueryHelpers.ParseQuery(new Uri(authorize).Query)["state"].ToString();
            var cookie = step1.Headers.GetValues("Set-Cookie").First(c => c.StartsWith(CentralLoginHandler.StateCookie + "=", StringComparison.Ordinal));
            var stateCookie = cookie.Split(';')[0];

            using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/auth/central?code={Code}&state={Uri.EscapeDataString(state)}");
            request.Headers.Add("Cookie", stateCookie);
            var step2 = await Client.SendAsync(request);
            Assert.Equal(HttpStatusCode.Redirect, step2.StatusCode);
            var session = step2.Headers.TryGetValues("Set-Cookie", out var values) && values.Any(v => v.StartsWith("tecnm_at=", StringComparison.Ordinal));
            return (step2.Headers.Location!.ToString(), session);
        }
    }

    private async Task<Env> CreateEnvAsync(bool? autoProvision = null, string? raceEmail = null)
    {
        var db = await CreateDatabaseAsync();
        var central = new FakeExchange();
        var settings = new Dictionary<string, string?>
        {
            ["Auth:SpaBaseUrl"] = Spa,
            ["Auth:AllowedEmailDomains:0"] = Domain,
            ["Auth:LoginControl:BaseUrl"] = "https://login.test",
            ["Auth:LoginControl:ModuleId"] = Guid.NewGuid().ToString(),
            ["Auth:LoginControl:ApiKey"] = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N"),
        };
        // Sin valor = el de la configuración por omisión (debe ser false).
        if (autoProvision is { } value)
        {
            settings["Auth:LoginControl:AutoProvision"] = value ? "true" : "false";
        }

        var factory = new ApiFactory(db.ConnectionString, settings, configureTestServices: services =>
        {
            services.AddHttpClient(nameof(CentralLoginHandler)).ConfigurePrimaryHttpMessageHandler(() => central);
            if (raceEmail is not null)
            {
                services.ConfigureDbContext<TecnmInventarioDbContext>(o => o.AddInterceptors(new RaceInterceptor(db.ConnectionString, raceEmail)));
            }
        });
        return new Env { Db = db, Factory = factory, Client = Fase52PerimetroTests.NewClient(factory), Central = central };
    }

    private static void AssertRejected((string Location, bool SessionCookie) result)
    {
        Assert.Equal($"{Spa}/login?error={CentralLoginHandler.ErrorNoAccess}", result.Location);
        Assert.False(result.SessionCookie);
    }

    // ── Cliente HTTP del canje ─────────────────────────────────────────────

    [Fact]
    public async Task ClienteDelCanje_NoSigueRedirecciones()
    {
        await using var factory = new ApiFactory();
        var handlers = factory.Services.GetRequiredService<IHttpMessageHandlerFactory>();

        HttpMessageHandler handler = handlers.CreateHandler(nameof(CentralLoginHandler));
        while (handler is DelegatingHandler delegating) handler = delegating.InnerHandler!;

        var primary = Assert.IsType<SocketsHttpHandler>(handler);
        Assert.False(primary.AllowAutoRedirect);
    }

    // ── Vínculo por correo ─────────────────────────────────────────────────

    [DockerTheory]
    [InlineData("ADMIN")]
    [InlineData("TECNICO")]
    [InlineData("RESPONSABLE_AREA")]
    public async Task VincularPorCorreo_CuentaConRolMayor_Rechazado_SinVinculo(string role)
    {
        await using var env = await CreateEnvAsync();
        await env.InsertUserAsync("cl_alto", $"alto@{Domain}", role);
        env.Central.GoogleEmail = $"Alto@{Domain}";

        AssertRejected(await env.LoginAsync());
        Assert.Equal(0, await env.LinksAsync());
    }

    [DockerFact]
    public async Task VincularPorCorreo_UsuarioGeneralDeDominioPermitido_Vincula_Y_Audita()
    {
        await using var env = await CreateEnvAsync();
        var userId = await env.InsertUserAsync("cl_general", $"general@{Domain}", "USUARIO_GENERAL");
        env.Central.MicrosoftEmail = $"general@{Domain}";

        var result = await env.LoginAsync();

        Assert.Equal($"{Spa}/", result.Location);
        Assert.True(result.SessionCookie);
        Assert.Equal(userId, await env.Db.ScalarAsync<long>(
            $"SELECT user_id FROM inventario.user_external_logins WHERE provider = '{CentralLoginHandler.Provider}'"));
        Assert.Equal(1, await env.Db.ScalarAsync<long>(
            "SELECT count(*) FROM inventario.audit_log WHERE table_name = 'user_external_logins' AND action = 'INSERT'"));
    }

    [DockerFact]
    public async Task VincularPorCorreo_DominioNoPermitido_Rechazado()
    {
        await using var env = await CreateEnvAsync();
        await env.InsertUserAsync("cl_ajeno", "ajeno@otro.test", "USUARIO_GENERAL");
        env.Central.GoogleEmail = "ajeno@otro.test";

        AssertRejected(await env.LoginAsync());
        Assert.Equal(0, await env.LinksAsync());
    }

    // ── Alta automática ────────────────────────────────────────────────────

    [DockerFact]
    public async Task SinCuenta_AltaAutomaticaPorOmisionApagada_NoCrea()
    {
        await using var env = await CreateEnvAsync(autoProvision: null);
        env.Central.MicrosoftEmail = $"nuevo@{Domain}";

        AssertRejected(await env.LoginAsync());
        Assert.Equal(0, await env.UsersWithEmailAsync($"nuevo@{Domain}"));
    }

    [DockerFact]
    public async Task SinCuenta_AltaAutomaticaEncendida_CreaUsuarioGeneral()
    {
        await using var env = await CreateEnvAsync(autoProvision: true);
        env.Central.MicrosoftEmail = $"nuevo@{Domain}";

        var result = await env.LoginAsync();

        Assert.Equal($"{Spa}/", result.Location);
        Assert.Equal("USUARIO_GENERAL", await env.Db.ScalarAsync<string>($"""
            SELECT r.code FROM inventario.app_users u JOIN inventario.roles r ON r.role_id = u.role_id
            WHERE u.email = 'nuevo@{Domain}'
            """));
    }

    [DockerTheory]
    [InlineData("inactivo", false)]
    [InlineData("activo", true)]
    public async Task CuentaInactivaOBorradaConEseCorreo_Rechazado_SinCrearOtra(string status, bool deleted)
    {
        await using var env = await CreateEnvAsync(autoProvision: true);
        await env.InsertUserAsync("cl_baja", $"baja@{Domain}", "USUARIO_GENERAL", status, deleted);
        env.Central.MicrosoftEmail = $"baja@{Domain}";

        AssertRejected(await env.LoginAsync());
        Assert.Equal(1, await env.UsersWithEmailAsync($"baja@{Domain}"));
        Assert.Equal(0, await env.LinksAsync());
    }

    [DockerFact]
    public async Task UsernameDeUnaCuentaInactiva_Rechazado_SinCrear()
    {
        await using var env = await CreateEnvAsync(autoProvision: true);
        await env.InsertUserAsync("maria", "maria@otro.test", "USUARIO_GENERAL", "inactivo");
        env.Central.MicrosoftEmail = $"maria@{Domain}";

        AssertRejected(await env.LoginAsync());
        Assert.Equal(0, await env.UsersWithEmailAsync($"maria@{Domain}"));
    }

    // C2c (B2): el username derivado del correo cumple las mismas reglas que el alta manual
    // (RegisterValidator: ^[a-z0-9._-]+$ y como máximo DbFieldLengths.Users.Username); si no, rechazo sin filas.
    [DockerTheory]
    [InlineData("josé.pérez")]
    [InlineData("o'brien")]
    [InlineData("ana+inventario")]
    [InlineData("ñandú")]
    [InlineData("nombre-con-sesenta-y-un-caracteres-en-la-parte-local-xxxxxxxx")]
    public async Task AltaAutomatica_UsernameDerivadoInvalido_Rechazado_SinFilas(string localPart)
    {
        Assert.True(localPart.Length <= 64);
        var email = $"{localPart}@{Domain}";
        await using var env = await CreateEnvAsync(autoProvision: true);
        env.Central.MicrosoftEmail = email;

        AssertRejected(await env.LoginAsync());
        Assert.Equal(0, await env.UsersWithEmailAsync(email));
        Assert.Equal(0, await env.LinksAsync());
        Assert.Equal(0, await env.Db.ScalarAsync<long>(
            "SELECT count(*) FROM inventario.audit_log WHERE table_name IN ('app_users', 'user_external_logins')"));
    }

    [DockerFact]
    public async Task AltaAutomatica_UsernameDeUnaCuentaBorrada_Rechazado_SinCrear()
    {
        await using var env = await CreateEnvAsync(autoProvision: true);
        // Cuenta activa pero borrada (is_deleted): su username sigue ocupando el índice único.
        await env.InsertUserAsync("lucia", "lucia@otro.test", "USUARIO_GENERAL", "activo", deleted: true);
        env.Central.MicrosoftEmail = $"lucia@{Domain}";

        AssertRejected(await env.LoginAsync());
        Assert.Equal(0, await env.UsersWithEmailAsync($"lucia@{Domain}"));
        Assert.Equal(1, await env.Db.ScalarAsync<long>("SELECT count(*) FROM inventario.app_users WHERE lower(username) LIKE 'lucia%'"));
        Assert.Equal(0, await env.LinksAsync());
    }

    [DockerFact]
    public async Task AltaAutomatica_UsernameValidoConPuntoGuionYGuionBajo_Crea()
    {
        var email = $"ana.maria_lopez-1@{Domain}";
        await using var env = await CreateEnvAsync(autoProvision: true);
        env.Central.MicrosoftEmail = email;

        var result = await env.LoginAsync();

        Assert.Equal($"{Spa}/", result.Location);
        Assert.Equal("ana.maria_lopez-1", await env.Db.ScalarAsync<string>(
            $"SELECT username FROM inventario.app_users WHERE email = '{email}'"));
    }

    [DockerFact]
    public async Task CarreraEnElAlta_23505_RechazoLimpio_SinFilasAMedias()
    {
        var email = $"carrera@{Domain}";
        await using var env = await CreateEnvAsync(autoProvision: true, raceEmail: email);
        env.Central.MicrosoftEmail = email;

        AssertRejected(await env.LoginAsync());
        // Solo queda la cuenta que "ganó" la carrera; la del alta se revirtió completa.
        Assert.Equal(1, await env.UsersWithEmailAsync(email));
        Assert.Equal("carrera_ganadora", await env.Db.ScalarAsync<string>($"SELECT username FROM inventario.app_users WHERE email = '{email}'"));
        Assert.Equal(0, await env.LinksAsync());
        Assert.Equal(0, await env.Db.ScalarAsync<long>(
            "SELECT count(*) FROM inventario.audit_log WHERE table_name IN ('app_users', 'user_external_logins')"));
    }
}
