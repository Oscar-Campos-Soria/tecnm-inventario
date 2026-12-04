using System.Net;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TecnmInventario.Api.Common.Behaviors;
using TecnmInventario.Api.Common.Security;
using TecnmInventario.Api.Core.Entities;
using TecnmInventario.Api.Data;
using TecnmInventario.Api.Features.Auth.CentralLogin;
using TecnmInventario.Api.Features.Auth.Shared;

namespace TecnmInventario.Api.Tests;

// Receptor de LoginControl: state en cookie, canje desde el backend, vínculo por UUID o por correo único, nunca alta.
public class CentralLoginTests
{
    private static readonly Guid CentralId = Guid.Parse("11111111-2222-3333-4444-555555555555");
    private static readonly string Code = new('a', 64);
    private const string State = "estado-de-prueba-con-mas-de-32-caracteres_ok";

    private sealed class Sessions : IAuthSessionIssuer
    {
        public List<long> Issued { get; } = [];
        public List<long> CookiesWritten { get; } = [];

        public Task<IssuedSession> IssueAsync(AppUser user, Guid? familyId, CancellationToken cancellationToken)
        {
            Issued.Add(user.UserId);
            return Task.FromResult(new IssuedSession(new RefreshToken { UserId = user.UserId }, null!, null!));
        }

        public void WriteCookies(IssuedSession session) => CookiesWritten.Add(session.RefreshToken.UserId);

        public Task<AuthUserResponse> BuildProfileAsync(AppUser user, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    // LoginControl falso: cuenta los canjes y responde lo que la prueba indique.
    private sealed class FakeCentral(HttpStatusCode status, string body) : HttpMessageHandler, IHttpClientFactory
    {
        public int Exchanges { get; private set; }
        public string? Authorization { get; private set; }
        public string? Accept { get; private set; }

        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Exchanges++;
            Authorization = request.Headers.Authorization?.ToString();
            Accept = request.Headers.Accept.ToString();
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }

    private sealed class Harness
    {
        public TecnmInventarioDbContext Context { get; } = TestDb.Create();
        public Sessions Sessions { get; } = new();
        public RecordingAuditLogService Audit { get; } = new();
        public DefaultHttpContext Http { get; } = new();
        public FakeCentral Central { get; }
        public TransactionHooks Hooks { get; } = new(NullLogger<TransactionHooks>.Instance);

        public Harness(string? googleEmail, string? microsoftEmail = null, HttpStatusCode status = HttpStatusCode.OK)
        {
            Central = new FakeCentral(status, status == HttpStatusCode.OK
                ? $$$"""{"user":{"id":"{{{CentralId}}}","firstNames":"Juan","paternalLastName":"Pérez","maternalLastName":null,"googleEmail":{{{Json(googleEmail)}}},"microsoftEmail":{{{Json(microsoftEmail)}}}}}"""
                : """{"message":"No fue posible autorizar el acceso."}""");
            var now = DateTime.UtcNow;
            Context.AddRange(
                new Role { RoleId = 4, Code = "USUARIO_GENERAL", Name = "Usuario", CreatedAt = now, UpdatedAt = now, Version = 1 },
                User(1, "juan", "juan.perez@tecnm.mx"), User(2, "ana", "ana@tecnm.mx"), User(3, "ana2", "ANA@tecnm.mx"));
            Context.SaveChanges();

            AppUser User(long id, string username, string email) => new()
            {
                UserId = id, Username = username, Email = email, PasswordHash = "x", FirstName = username, LastName = "Prueba",
                RoleId = 4, Status = "activo", CreatedAt = now, UpdatedAt = now, Version = 1
            };
        }

        public Task<CentralLoginResponse> Run(string? ticket, string? code, string? state, string? cookie = State,
            string[]? allowedDomains = null, bool autoProvision = true, string studentPattern = "")
        {
            if (cookie is not null) Http.Request.Headers.Cookie = $"{CentralLoginHandler.StateCookie}={cookie}";
            var options = Options.Create(new AuthOptions
            {
                SpaBaseUrl = "https://inv.test",
                AllowedEmailDomains = allowedDomains ?? [],
                LoginControl = new() { BaseUrl = "https://login.test", ModuleId = Guid.NewGuid().ToString(), ApiKey = new string('k', 64),
                    AutoProvision = autoProvision, StudentEmailPattern = studentPattern },
            });
            return new CentralLoginHandler(Context, new HttpContextAccessor { HttpContext = Http }, Central, Sessions, Audit, options,
                    NullLogger<CentralLoginHandler>.Instance, Hooks)
                .Handle(new CentralLoginCommand(ticket, code, state), default).AsTask();
        }

        private static string Json(string? value) => value is null ? "null" : $"\"{value}\"";
    }

    [Fact]
    public async Task Paso1_guarda_state_en_cookie_y_manda_a_autorizar_en_LoginControl()
    {
        var h = new Harness("juan.perez@tecnm.mx");
        var result = await h.Run(new string('b', 64), null, null, cookie: null);

        Assert.StartsWith("https://login.test/api/modules/authorize?ticket=", result.RedirectUrl);
        var setCookie = h.Http.Response.Headers.SetCookie.ToString();
        Assert.Contains(CentralLoginHandler.StateCookie, setCookie);
        Assert.Contains("httponly", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("no-referrer", h.Http.Response.Headers["Referrer-Policy"]);
        Assert.Equal(0, h.Central.Exchanges);
    }

    [Fact]
    public async Task State_distinto_no_canjea()
    {
        var h = new Harness("juan.perez@tecnm.mx");
        var result = await h.Run(null, Code, State, cookie: "otro-estado-que-no-coincide-con-el-recibido");

        Assert.EndsWith($"/login?error={CentralLoginHandler.ErrorFailed}", result.RedirectUrl);
        Assert.Equal(0, h.Central.Exchanges);
        Assert.Empty(h.Sessions.Issued);
    }

    [Fact]
    public async Task Correo_unico_crea_vinculo_auditado_y_la_siguiente_vez_entra_por_UUID()
    {
        var h = new Harness("Juan.Perez@tecnm.mx");
        var result = await h.Run(null, Code, State, allowedDomains: ["tecnm.mx"]);

        Assert.Equal("https://inv.test/", result.RedirectUrl);
        Assert.Equal([1L], h.Sessions.Issued);
        // Las cookies se escriben solo al confirmar la transacción, no antes.
        Assert.Empty(h.Sessions.CookiesWritten);
        await h.Hooks.RunCommitAsync();
        Assert.Equal([1L], h.Sessions.CookiesWritten);
        Assert.StartsWith("Bearer ", h.Central.Authorization);
        var link = Assert.Single(h.Context.UserExternalLogins);
        Assert.Equal((CentralLoginHandler.Provider, CentralId.ToString(), 1L), (link.Provider, link.Subject, link.UserId));
        Assert.Equal(("user_external_logins", "INSERT"), (h.Audit.Entries.Single().TableName, h.Audit.Entries.Single().Action));

        // Ya ligado: entra aunque LoginControl ya no traiga un correo que coincida, y no se vuelve a auditar.
        var again = new Harness("otro@correo.mx");
        again.Context.UserExternalLogins.Add(new UserExternalLogin
            { UserId = 2, Provider = CentralLoginHandler.Provider, Subject = CentralId.ToString(), Email = "ana@tecnm.mx", LinkedAt = DateTime.UtcNow });
        again.Context.SaveChanges();
        await again.Run(null, Code, State, allowedDomains: ["tecnm.mx"]);
        Assert.Equal([2L], again.Sessions.Issued);
        Assert.Empty(again.Audit.Entries);
    }

    [Fact]
    public async Task Sin_cuenta_rechaza_sin_crear_usuario()
    {
        var h = new Harness("desconocido@tecnm.mx");
        var result = await h.Run(null, Code, State);

        Assert.EndsWith($"/login?error={CentralLoginHandler.ErrorNoAccess}", result.RedirectUrl);
        Assert.Equal(3, h.Context.AppUsers.Count());
        Assert.Empty(h.Context.UserExternalLogins);
        Assert.Empty(h.Sessions.Issued);
    }

    private const string MonclovaDomain = "monclova.tecnm.mx";
    private const string StudentPattern = @"^i\d{8}@monclova\.tecnm\.mx$";

    [Fact]
    public async Task Alumno_nuevo_se_crea_como_usuario_general_sin_pantalla()
    {
        var h = new Harness("i22050341@monclova.tecnm.mx");
        var result = await h.Run(null, Code, State, allowedDomains: [MonclovaDomain], studentPattern: StudentPattern);

        Assert.Equal("https://inv.test/", result.RedirectUrl);
        var nuevo = Assert.Single(h.Context.AppUsers.Where(u => u.Email == "i22050341@monclova.tecnm.mx"));
        Assert.Equal("sso", nuevo.AuthSource);
        Assert.Null(nuevo.PasswordHash);
        Assert.Equal(4, nuevo.RoleId);              // USUARIO_GENERAL, nunca mayor
        Assert.True(nuevo.WelcomeSeen);             // alumno: entra directo, sin pantalla
        Assert.Equal("i22050341", nuevo.Username);
        Assert.Equal([nuevo.UserId], h.Sessions.Issued);
        var link = Assert.Single(h.Context.UserExternalLogins);
        Assert.Equal((CentralLoginHandler.Provider, CentralId.ToString(), nuevo.UserId), (link.Provider, link.Subject, link.UserId));
        // Dos auditorías INSERT: la cuenta y el vínculo.
        Assert.Equal(2, h.Audit.Entries.Count);
        Assert.All(h.Audit.Entries, e => Assert.Equal("INSERT", e.Action));
    }

    [Fact]
    public async Task Profesor_nuevo_se_crea_con_pantalla_pendiente()
    {
        var h = new Harness("javier.mc@monclova.tecnm.mx");
        await h.Run(null, Code, State, allowedDomains: [MonclovaDomain], studentPattern: StudentPattern);

        var nuevo = Assert.Single(h.Context.AppUsers.Where(u => u.Email == "javier.mc@monclova.tecnm.mx"));
        Assert.Equal("sso", nuevo.AuthSource);
        Assert.False(nuevo.WelcomeSeen);            // profesor: ve la pantalla una vez
        Assert.Equal(4, nuevo.RoleId);
    }

    [Fact]
    public async Task Alta_automatica_apagada_no_crea_y_rechaza()
    {
        var h = new Harness("i22050341@monclova.tecnm.mx");
        var result = await h.Run(null, Code, State, allowedDomains: [MonclovaDomain], autoProvision: false, studentPattern: StudentPattern);

        Assert.EndsWith($"/login?error={CentralLoginHandler.ErrorNoAccess}", result.RedirectUrl);
        Assert.Equal(3, h.Context.AppUsers.Count());
        Assert.Empty(h.Sessions.Issued);
    }

    [Fact]
    public async Task Dominio_no_institucional_no_crea_y_rechaza()
    {
        var h = new Harness("ajeno@gmail.com");
        var result = await h.Run(null, Code, State, allowedDomains: [MonclovaDomain], studentPattern: StudentPattern);

        Assert.EndsWith($"/login?error={CentralLoginHandler.ErrorNoAccess}", result.RedirectUrl);
        Assert.Equal(3, h.Context.AppUsers.Count());
        Assert.Empty(h.Context.UserExternalLogins);
    }

    [Fact]
    public async Task Dos_usuarios_con_el_mismo_correo_rechaza()
    {
        var h = new Harness("ana@tecnm.mx");
        var result = await h.Run(null, Code, State, allowedDomains: ["tecnm.mx"]);

        Assert.EndsWith($"/login?error={CentralLoginHandler.ErrorNoAccess}", result.RedirectUrl);
        Assert.Empty(h.Sessions.Issued);
    }

    [Fact]
    public async Task Canje_rechazado_por_LoginControl_da_error_generico()
    {
        var h = new Harness("juan.perez@tecnm.mx", status: HttpStatusCode.BadRequest);
        var result = await h.Run(null, Code, State);

        Assert.EndsWith($"/login?error={CentralLoginHandler.ErrorFailed}", result.RedirectUrl);
        Assert.Equal(1, h.Central.Exchanges);
        Assert.Empty(h.Sessions.Issued);
        Assert.DoesNotContain("autorizar", result.RedirectUrl);
    }

    [Fact]
    public async Task Canje_403_sin_asignacion_vigente_dice_sin_acceso_y_pide_json()
    {
        var h = new Harness("juan.perez@tecnm.mx", status: HttpStatusCode.Forbidden);
        var result = await h.Run(null, Code, State);

        Assert.EndsWith($"/login?error={CentralLoginHandler.ErrorNoAccess}", result.RedirectUrl);
        Assert.Equal("application/json", h.Central.Accept);
        Assert.Empty(h.Sessions.Issued);
    }
}
