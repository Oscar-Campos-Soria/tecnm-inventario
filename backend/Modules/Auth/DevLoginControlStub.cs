using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using TecnmInventario.Api.Common.Security;

namespace TecnmInventario.Api.Modules.Auth;

/// <summary>
/// LoginControl FALSO, solo Development con Auth:LoginControl:DevStub=true (Program.cs lo mapea y el validador de
/// arranque lo prohíbe en cualquier otro entorno). Uso: poner Auth:LoginControl:BaseUrl al origen del backend
/// (http://localhost:5112), ModuleId (un GUID) y ApiKey cualquiera, y abrir
/// GET /api/modules/dev-launch?email=alguien@dominio-permitido: hace el recorrido completo del contrato.
/// shortcut: estado en memoria del proceso (se pierde al reiniciar), sin cierre central simulado.
/// </summary>
public static class DevLoginControlStub
{
    private static readonly ConcurrentDictionary<string, string> Tickets = new();   // ticket -> correo
    private static readonly ConcurrentDictionary<string, string> Codes = new();     // code -> correo
    private static readonly ConcurrentDictionary<Guid, DateTimeOffset> Sessions = new();

    public static void Map(WebApplication app, AuthOptions options)
    {
        var central = options.LoginControl;
        var receiver = $"{options.SpaBaseUrl.TrimEnd('/')}{ReceiverPath}";

        app.MapGet("/api/modules/dev-launch", (string email) =>
        {
            var ticket = Secret();
            Tickets[ticket] = email.Trim();
            return Results.Redirect(QueryHelpers.AddQueryString(receiver, "ticket", ticket));
        }).AllowAnonymous();

        app.MapGet("/api/modules/authorize", (string ticket, string state) =>
        {
            if (!Tickets.TryRemove(ticket, out var email)) return Results.BadRequest();
            var code = Secret();
            Codes[code] = email;
            return Results.Redirect(QueryHelpers.AddQueryString(receiver,
                new Dictionary<string, string?> { ["code"] = code, ["state"] = state }));
        }).AllowAnonymous();

        app.MapPost("/api/modules/exchange", (HttpRequest request, ExchangeRequest body) =>
        {
            if (!HasKey(request, central.ApiKey)) return Results.Unauthorized();
            if (body.Code is null || !Codes.TryRemove(body.Code, out var email)) return Results.BadRequest(new { message = "No fue posible autorizar el acceso." });
            var local = email.Split('@')[0];
            var session = Guid.NewGuid();
            var expires = DateTimeOffset.UtcNow.AddHours(8);
            Sessions[session] = expires;
            return Results.Ok(new
            {
                user = new
                {
                    id = new Guid(MD5.HashData(Encoding.UTF8.GetBytes(email.ToLowerInvariant()))), // estable por correo
                    firstNames = local, paternalLastName = "Dev", maternalLastName = (string?)null,
                    googleEmail = email, microsoftEmail = (string?)null,
                },
                session = new { id = session, expiresAt = expires },
            });
        }).AllowAnonymous();

        app.MapPost("/api/modules/validate-session", (HttpRequest request, ValidateRequest body) =>
            HasKey(request, central.ApiKey) && Sessions.TryGetValue(body.SessionId, out var expires) && expires > DateTimeOffset.UtcNow
                ? Results.NoContent() : Results.Unauthorized()).AllowAnonymous();

        MapUsers(app, central);
    }

    // API de consulta de usuarios (servidor a servidor): Bearer + X-Module-Id, solo personas ficticias.
    private static void MapUsers(WebApplication app, AuthOptions.LoginControlOptions central)
    {
        var domain = central.DevUserEmail.Contains('@') ? central.DevUserEmail.Split('@')[1] : "test.local";
        var people = new[]
        {
            Make("a1111111-1111-4111-8111-111111111111", "Laura", "Ramírez", "Soto", $"laura.ramirez@{domain}", null),
            Make("b2222222-2222-4222-8222-222222222222", "Carlos", "Mendoza", null, $"i22050341@{domain}", "22050341"),
        };

        bool Authorized(HttpRequest r) => HasKey(r, central.ApiKey) && r.Headers["X-Module-Id"].ToString() == central.ModuleId;
        IResult Check(HttpRequest r) => !HasKey(r, central.ApiKey) ? Results.Unauthorized() : Results.StatusCode(403);
        IResult One(IEnumerable<Person> found) => found.FirstOrDefault() is { } p ? Results.Ok(p.Json) : Results.NotFound();

        app.MapGet("/api/modules/users/by-email", (HttpRequest r, string email) => !Authorized(r) ? Check(r)
            : One(people.Where(p => string.Equals(p.Email, email.Trim(), StringComparison.OrdinalIgnoreCase)))).AllowAnonymous();
        app.MapGet("/api/modules/users/by-enrollment/{enrollment}", (HttpRequest r, string enrollment) => !Authorized(r) ? Check(r)
            : One(people.Where(p => p.Enrollment == enrollment))).AllowAnonymous();
        app.MapGet("/api/modules/users/{id:guid}", (HttpRequest r, Guid id) => !Authorized(r) ? Check(r)
            : One(people.Where(p => p.Id == id))).AllowAnonymous();
        app.MapGet("/api/modules/users", (HttpRequest r, Guid? id, string? email, string? enrollment, string? fullName) =>
        {
            if (!Authorized(r)) return Check(r);
            if (id is null && email is null && enrollment is null && fullName is null) return Results.BadRequest();
            var found = people.Where(p => (id is null || p.Id == id)
                && (email is null || string.Equals(p.Email, email, StringComparison.OrdinalIgnoreCase))
                && (enrollment is null || p.Enrollment == enrollment)
                && (fullName is null || p.FullKey == fullName));
            return Results.Ok(new { users = found.Select(p => p.Json) });
        }).AllowAnonymous();
    }

    private sealed record Person(Guid Id, string FullKey, string Email, string? Enrollment, object Json);

    private static Person Make(string id, string first, string paternal, string? maternal, string email, string? enrollment)
    {
        var guid = Guid.Parse(id);
        object json = new
        {
            id = guid, firstNames = first, paternalLastName = paternal, maternalLastName = maternal,
            googleEmail = email, microsoftEmail = (string?)null,
            student = enrollment is null ? null : new { enrollmentNumber = enrollment, career = "Ingeniería en Sistemas Computacionales", semester = 6 },
        };
        return new Person(guid, (first + paternal + maternal).ToLowerInvariant().Replace(" ", ""), email, enrollment, json);
    }

    private const string ReceiverPath = "/auth/remote-login";

    private static bool HasKey(HttpRequest request, string apiKey)
        => request.Headers.Authorization.ToString() == $"Bearer {apiKey}";

    private static string Secret() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();

    private sealed record ExchangeRequest(Guid ModuleId, string? Code);

    private sealed record ValidateRequest(Guid ModuleId, Guid UserId, Guid SessionId, DateTimeOffset ExpiresAt);
}
