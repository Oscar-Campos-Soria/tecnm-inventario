using System.Net;
using System.Text;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TecnmInventario.Api.Common.Behaviors;
using TecnmInventario.Api.Common.Errors;
using TecnmInventario.Api.Common.Security;
using TecnmInventario.Api.Core.Entities;
using TecnmInventario.Api.Data;
using TecnmInventario.Api.Modules.Auth;
using TecnmInventario.Api.Modules.Users;

namespace TecnmInventario.Api.Tests;

// Alta previa de personas de LoginControl: búsqueda en el directorio e importación idempotente.
public class UsersDirectoryTests
{
    private static readonly Guid LauraId = Guid.Parse("a1111111-1111-4111-8111-111111111111");
    private const string Domain = "monclova.tecnm.mx";

    private static string Person(Guid id, string? google, string? microsoft = null, bool student = false) =>
        "{\"id\":\"" + id + "\",\"firstNames\":\"Laura\",\"paternalLastName\":\"Ramírez\",\"maternalLastName\":\"Soto\","
        + $"\"googleEmail\":{Q(google)},\"microsoftEmail\":{Q(microsoft)}"
        + (student ? ",\"student\":{\"enrollmentNumber\":\"22050341\",\"careerId\":\"00000000-0000-4000-8000-000000000101\",\"careerName\":\"ISC\",\"semester\":6}" : "") + "}";

    private static string Q(string? v) => v is null ? "null" : $"\"{v}\"";

    // LoginControl falso: responde lo indicado y guarda las peticiones.
    private sealed class FakeCentral(Func<HttpRequestMessage, HttpResponseMessage> reply) : HttpMessageHandler, IHttpClientFactory
    {
        public List<HttpRequestMessage> Requests { get; } = [];
        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(reply(request));
        }
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private sealed class Harness
    {
        public TecnmInventarioDbContext Context { get; } = TestDb.Create();
        public RecordingAuditLogService Audit { get; } = new();
        public FakeCentral Central { get; }
        public UsersService Service { get; }

        public Harness(Func<HttpRequestMessage, HttpResponseMessage> reply, bool configured = true, bool withValidators = false)
        {
            Central = new FakeCentral(reply);
            var now = DateTime.UtcNow;
            Context.Add(new Role { RoleId = 4, Code = "USUARIO_GENERAL", Name = "Usuario", CreatedAt = now, UpdatedAt = now, Version = 1 });
            Context.SaveChanges();
            var options = Options.Create(new AuthOptions
            {
                AllowedEmailDomains = [Domain],
                LoginControl = configured
                    ? new() { BaseUrl = "https://login.test", ModuleId = Guid.NewGuid().ToString(), ApiKey = new string('k', 64) }
                    : new(),
            });
            var validation = withValidators
                ? new ValidationRunner(new ServiceCollection()
                    .AddSingleton<IValidator<SearchDirectoryQuery>, SearchDirectoryValidator>().BuildServiceProvider())
                : TestRunners.NoValidators;
            Service = new UsersService(Context, null!, validation, TestRunners.Inline,
                new LoginControlDirectoryClient(Central, options, NullLogger<LoginControlDirectoryClient>.Instance),
                Audit, options, NullLogger<UsersService>.Instance, null!, null!, null!);
        }

        public void AddUser(long id, string username, string email, string status = "activo")
        {
            var now = DateTime.UtcNow;
            Context.Add(new AppUser
            {
                UserId = id, Username = username, Email = email, FirstName = username, LastName = "X", RoleId = 4,
                Status = status, CreatedAt = now, UpdatedAt = now, Version = 1,
            });
            Context.SaveChanges();
        }
    }

    [Theory]
    [InlineData("ana@monclova.tecnm.mx", "/api/modules/users/by-email?email=ana@monclova.tecnm.mx")]
    [InlineData("22050341", "/api/modules/users/by-enrollment/22050341")]
    [InlineData("  Laura  Ramírez Soto ", "/api/modules/users?fullName=lauraram%C3%ADrezsoto")]
    public void Detecta_el_filtro_por_correo_matricula_o_nombre(string q, string expected)
        => Assert.Equal(expected, LoginControlDirectoryClient.PathFor(q));

    [Fact]
    public async Task Busqueda_menor_a_3_caracteres_es_error_de_validacion()
    {
        var h = new Harness(_ => Json(HttpStatusCode.OK, "{}"), withValidators: true);
        await Assert.ThrowsAsync<TecnmInventario.Api.Common.Errors.ValidationException>(
            () => h.Service.SearchDirectoryAsync(new SearchDirectoryQuery(" ab "), default));
        Assert.Empty(h.Central.Requests);
    }

    [Fact]
    public async Task Busqueda_por_nombre_manda_headers_descarta_sin_dominio_y_marca_cuenta_local()
    {
        var other = Guid.NewGuid();
        var h = new Harness(_ => Json(HttpStatusCode.OK, "{\"users\":[" + Person(LauraId, "x@gmail.com", "Laura@" + Domain, student: true)
            + "," + Person(other, "otra@gmail.com") + "]}"));
        h.AddUser(7, "laura", "laura@" + Domain);

        var result = Assert.Single(await h.Service.SearchDirectoryAsync(new SearchDirectoryQuery("Laura Ramírez Soto"), default));

        Assert.Equal(new DirectoryUserResponse(LauraId, "Laura Ramírez Soto", "laura@" + Domain, "22050341", "ISC", 6, 7), result);
        var request = h.Central.Requests.Single();
        Assert.Equal("Bearer " + new string('k', 64), request.Headers.Authorization!.ToString());
        Assert.True(request.Headers.Contains("X-Module-Id"));
        Assert.Contains("fullName=lauraram", request.RequestUri!.Query);
    }

    [Fact]
    public async Task Busqueda_por_correo_usa_by_email_y_404_es_lista_vacia()
    {
        var h = new Harness(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        Assert.Empty(await h.Service.SearchDirectoryAsync(new SearchDirectoryQuery("nadie@" + Domain), default));
        Assert.StartsWith("/api/modules/users/by-email", h.Central.Requests.Single().RequestUri!.PathAndQuery);
    }

    [Theory]
    [InlineData(500)]
    [InlineData(401)]
    [InlineData(403)]
    public async Task Respuesta_de_error_de_LoginControl_es_503(int status)
    {
        var h = new Harness(_ => new HttpResponseMessage((HttpStatusCode)status));
        var ex = await Assert.ThrowsAsync<ExternalServiceUnavailableException>(
            () => h.Service.SearchDirectoryAsync(new SearchDirectoryQuery("Laura Ramírez"), default));
        Assert.Equal("No se pudo consultar LoginControl. Inténtalo más tarde.", ex.Message);
    }

    [Fact]
    public async Task Caida_de_red_o_sin_configurar_es_503()
    {
        var down = new Harness(_ => throw new HttpRequestException("boom"));
        await Assert.ThrowsAsync<ExternalServiceUnavailableException>(
            () => down.Service.SearchDirectoryAsync(new SearchDirectoryQuery("Laura Ramírez"), default));
        var unconfigured = new Harness(_ => Json(HttpStatusCode.OK, "{}"), configured: false);
        await Assert.ThrowsAsync<ExternalServiceUnavailableException>(
            () => unconfigured.Service.SearchDirectoryAsync(new SearchDirectoryQuery("Laura Ramírez"), default));
    }

    [Fact]
    public async Task Importar_crea_cuenta_sso_con_vinculo_auditado_y_es_idempotente()
    {
        var h = new Harness(_ => Json(HttpStatusCode.OK, Person(LauraId, "Laura.Ramirez@" + Domain)));

        var first = await h.Service.ImportDirectoryUserAsync(new ImportDirectoryUserCommand(LauraId), default);
        Assert.True(first.Created);
        Assert.Equal("Laura Ramírez Soto", first.FullName);
        var user = h.Context.AppUsers.Single(u => u.UserId == first.UserId);
        Assert.Equal(("laura.ramirez@" + Domain, "sso", null, 4L, "activo", "laura.ramirez"),
            (user.Email, user.AuthSource, user.PasswordHash, user.RoleId, user.Status, user.Username));
        Assert.Equal(LauraId.ToString(), Assert.Single(h.Context.UserExternalLogins).Subject);
        Assert.Equal(["app_users", "user_external_logins"], h.Audit.Entries.Select(e => e.TableName));
        Assert.All(h.Audit.Entries, e => Assert.Equal("INSERT", e.Action));

        var second = await h.Service.ImportDirectoryUserAsync(new ImportDirectoryUserCommand(LauraId), default);
        Assert.False(second.Created);
        Assert.Equal(first.UserId, second.UserId);
        Assert.Equal(2, h.Audit.Entries.Count);
        Assert.Single(h.Central.Requests);
    }

    [Fact]
    public async Task Importar_liga_la_cuenta_existente_por_correo_sin_crear_otra()
    {
        var h = new Harness(_ => Json(HttpStatusCode.OK, Person(LauraId, "laura@" + Domain)));
        h.AddUser(7, "laura", "Laura@" + Domain);

        var result = await h.Service.ImportDirectoryUserAsync(new ImportDirectoryUserCommand(LauraId), default);

        Assert.Equal((7L, false), (result.UserId, result.Created));
        Assert.Single(h.Context.AppUsers);
        Assert.Equal(7L, Assert.Single(h.Context.UserExternalLogins).UserId);
        Assert.Equal("user_external_logins", Assert.Single(h.Audit.Entries).TableName);
    }

    [Fact]
    public async Task Importar_rechaza_cuenta_ya_ligada_a_otra_persona_y_correos_ambiguos()
    {
        var h = new Harness(_ => Json(HttpStatusCode.OK, Person(LauraId, "laura@" + Domain)));
        h.AddUser(7, "laura", "laura@" + Domain);
        h.Context.Add(new UserExternalLogin
            { UserId = 7, Provider = AuthService.Provider, Subject = Guid.NewGuid().ToString(), Email = "laura@" + Domain, LinkedAt = DateTime.UtcNow });
        h.Context.SaveChanges();
        await Assert.ThrowsAsync<BusinessRuleViolationException>(
            () => h.Service.ImportDirectoryUserAsync(new ImportDirectoryUserCommand(LauraId), default));

        var amb = new Harness(_ => Json(HttpStatusCode.OK, Person(LauraId, "a@" + Domain, "b@" + Domain)));
        amb.AddUser(1, "a", "a@" + Domain);
        amb.AddUser(2, "b", "b@" + Domain);
        await Assert.ThrowsAsync<BusinessRuleViolationException>(
            () => amb.Service.ImportDirectoryUserAsync(new ImportDirectoryUserCommand(LauraId), default));
    }

    [Fact]
    public async Task Importar_sin_correo_permitido_se_rechaza_y_persona_inexistente_es_404()
    {
        var h = new Harness(_ => Json(HttpStatusCode.OK, Person(LauraId, "laura@gmail.com")));
        await Assert.ThrowsAsync<BusinessRuleViolationException>(
            () => h.Service.ImportDirectoryUserAsync(new ImportDirectoryUserCommand(LauraId), default));
        Assert.Empty(h.Context.AppUsers);

        var missing = new Harness(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        var ex = await Assert.ThrowsAsync<KeyNotFoundException>(
            () => missing.Service.ImportDirectoryUserAsync(new ImportDirectoryUserCommand(LauraId), default));
        Assert.Equal("La persona no existe en LoginControl.", ex.Message);
    }
}
