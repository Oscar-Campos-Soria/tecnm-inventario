using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using TecnmInventario.Api.Common.Security;
using TecnmInventario.Api.Data;

namespace TecnmInventario.Api.Modules.Auth;

/// <summary>
/// Contrato sección 6: POST {BaseUrl}/api/modules/validate-session.
/// - 204 = vigente.
/// - 401, 403 o 404 = rechazo explícito: se deniega y se cierra la sesión local (se revocan los refresh tokens
///   de esa sesión central).
/// - Error de red, timeout u otro estado (5xx, 429…) = LoginControl no disponible (decisión D1): NO se revoca;
///   la sesión se conserva hasta su vencimiento central (claim cexp) con un aviso en el log. Vencida, se deniega
///   sin revocar.
/// shortcut: un "vigente" (o "no disponible") se recuerda 60 s por sessionId, así que un cierre central tarda hasta
/// 60 s en notarse y una caída no se consulta en cada petición; bajar CacheSeconds si hace falta cierre inmediato.
/// </summary>
public sealed class CentralSessionValidator(
    IHttpClientFactory httpClients, IMemoryCache cache, IOptions<AuthOptions> options,
    TecnmInventarioDbContext context, ILogger<CentralSessionValidator> logger)
{
    public const int CacheSeconds = 60;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private enum Verdict { Valid, Rejected, Unavailable, NotConfigured }

    public async Task<bool> IsValidAsync(CentralSession session, CancellationToken cancellationToken)
    {
        var key = $"central-session:{session.SessionId}";
        if (cache.TryGetValue(key, out _)) return true;

        switch (await CallAsync(session, cancellationToken))
        {
            case Verdict.Valid:
                cache.Set(key, true, TimeSpan.FromSeconds(CacheSeconds));
                return true;

            case Verdict.Unavailable:
                var remaining = session.ExpiresAt - DateTimeOffset.UtcNow;
                if (remaining <= TimeSpan.Zero)
                {
                    logger.LogWarning("LoginControl no responde y la sesión central {SessionId} ya venció: se deniega sin revocar", session.SessionId);
                    return false;
                }

                logger.LogWarning("LoginControl no responde: se conserva la sesión central {SessionId} hasta {ExpiresAt}",
                    session.SessionId, session.ExpiresAt);
                cache.Set(key, true, remaining < TimeSpan.FromSeconds(CacheSeconds) ? remaining : TimeSpan.FromSeconds(CacheSeconds));
                return true;

            case Verdict.NotConfigured:
                logger.LogError("Sesión central {SessionId} sin LoginControl configurado: se deniega", session.SessionId);
                return false;

            default:
                var tokens = await context.RefreshTokens
                    .Where(t => t.CentralSessionId == session.SessionId && t.RevokedAt == null).ToListAsync(CancellationToken.None);
                foreach (var token in tokens) token.RevokedAt = DateTime.UtcNow;
                if (tokens.Count > 0) await context.SaveChangesAsync(CancellationToken.None);
                return false;
        }
    }

    private async Task<Verdict> CallAsync(CentralSession session, CancellationToken cancellationToken)
    {
        var central = options.Value.LoginControl;
        if (!central.IsConfigured) return Verdict.NotConfigured;
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(Timeout);
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{central.BaseUrl.TrimEnd('/')}/api/modules/validate-session")
            {
                Content = JsonContent.Create(new
                {
                    moduleId = Guid.Parse(central.ModuleId),
                    userId = session.UserId,
                    sessionId = session.SessionId,
                    expiresAt = session.ExpiresAt,
                }),
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", central.ApiKey);
            using var response = await httpClients.CreateClient("CentralLogin").SendAsync(request, timeout.Token);
            if (response.StatusCode == HttpStatusCode.NoContent) return Verdict.Valid;
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NotFound)
            {
                logger.LogInformation("LoginControl rechazó la sesión central ({Status})", (int)response.StatusCode);
                return Verdict.Rejected;
            }

            logger.LogWarning("LoginControl respondió {Status} al validar la sesión central: se trata como no disponible", (int)response.StatusCode);
            return Verdict.Unavailable;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("No se pudo validar la sesión central: {Error}", ex.GetType().Name);
            return Verdict.Unavailable;
        }
    }
}
