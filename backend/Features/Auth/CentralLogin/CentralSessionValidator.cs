using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using TecnmInventario.Api.Common.Security;
using TecnmInventario.Api.Data;

namespace TecnmInventario.Api.Features.Auth.CentralLogin;

/// <summary>
/// Contrato sección 6: POST {BaseUrl}/api/modules/validate-session. 204 = vigente; 401, error de red o timeout =
/// se deniega y se cierra la sesión local (se revocan los refresh tokens de esa sesión central).
/// shortcut: un "vigente" se recuerda 60 s por sessionId, así que un cierre central tarda hasta 60 s en notarse;
/// bajar CacheSeconds si hace falta cierre inmediato.
/// </summary>
public sealed class CentralSessionValidator(
    IHttpClientFactory httpClients, IMemoryCache cache, IOptions<AuthOptions> options,
    TecnmInventarioDbContext context, ILogger<CentralSessionValidator> logger)
{
    public const int CacheSeconds = 60;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    public async Task<bool> IsValidAsync(CentralSession session, CancellationToken cancellationToken)
    {
        var key = $"central-session:{session.SessionId}";
        if (cache.TryGetValue(key, out _)) return true;

        if (await CallAsync(session, cancellationToken))
        {
            cache.Set(key, true, TimeSpan.FromSeconds(CacheSeconds));
            return true;
        }

        var tokens = await context.RefreshTokens
            .Where(t => t.CentralSessionId == session.SessionId && t.RevokedAt == null).ToListAsync(CancellationToken.None);
        foreach (var token in tokens) token.RevokedAt = DateTime.UtcNow;
        if (tokens.Count > 0) await context.SaveChangesAsync(CancellationToken.None);
        return false;
    }

    private async Task<bool> CallAsync(CentralSession session, CancellationToken cancellationToken)
    {
        var central = options.Value.LoginControl;
        if (!central.IsConfigured) return false;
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
            using var response = await httpClients.CreateClient(nameof(CentralLoginHandler)).SendAsync(request, timeout.Token);
            if (response.StatusCode == System.Net.HttpStatusCode.NoContent) return true;
            logger.LogInformation("LoginControl rechazó la sesión central ({Status})", (int)response.StatusCode);
            return false;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("No se pudo validar la sesión central: {Error}", ex.GetType().Name);
            return false;
        }
    }
}
