using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using TecnmInventario.Api.Common.Security;

namespace TecnmInventario.Api.Features.Auth.CentralLogin;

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
    }

    private const string ReceiverPath = "/auth/remote-login";

    private static bool HasKey(HttpRequest request, string apiKey)
        => request.Headers.Authorization.ToString() == $"Bearer {apiKey}";

    private static string Secret() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();

    private sealed record ExchangeRequest(Guid ModuleId, string? Code);

    private sealed record ValidateRequest(Guid ModuleId, Guid UserId, Guid SessionId, DateTimeOffset ExpiresAt);
}
