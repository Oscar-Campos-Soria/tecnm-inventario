using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Mediator;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TecnmInventario.Api.Common.Audit;
using TecnmInventario.Api.Common.Behaviors;
using TecnmInventario.Api.Common.Security;
using TecnmInventario.Api.Core.Entities;
using TecnmInventario.Api.Data;
using TecnmInventario.Api.Features.Auth.Shared;

namespace TecnmInventario.Api.Features.Auth.CentralLogin;

/// <summary>
/// Contrato del receptor (LoginControl specs/module-access.spec.md): state propio en cookie HttpOnly/Secure/Lax,
/// comparación en tiempo constante, cookie borrada antes de canjear, canje con API key solo desde el backend.
/// Vincula por user_external_logins (provider "logincontrol", subject = UUID) o, la primera vez, por correo con
/// exactamente un usuario activo. Nunca crea usuarios.
/// </summary>
public sealed partial class CentralLoginHandler : ICommandHandler<CentralLoginCommand, CentralLoginResponse>
{
    public const string Provider = "logincontrol";
    public const string StateCookie = "tecnm_lc_state";
    public const string CookiePath = "/api/auth/central";

    // Códigos que la SPA traduce en /login?error=...
    public const string ErrorNotConfigured = "central_no_configurado";
    public const string ErrorFailed = "central_fallido";
    public const string ErrorNoAccess = "central_sin_acceso";

    private static readonly TimeSpan StateLifetime = TimeSpan.FromMinutes(2); // guía de integración: Max-Age=120; el ticket vive 60 s
    private static readonly TimeSpan ExchangeTimeout = TimeSpan.FromSeconds(10);

    private readonly TecnmInventarioDbContext _context;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IHttpClientFactory _httpClients;
    private readonly IAuthSessionIssuer _sessions;
    private readonly IAuditLogService _auditLog;
    private readonly AuthOptions _options;
    private readonly ILogger<CentralLoginHandler> _logger;
    private readonly ITransactionHooks _hooks;

    public CentralLoginHandler(
        TecnmInventarioDbContext context,
        IHttpContextAccessor httpContextAccessor,
        IHttpClientFactory httpClients,
        IAuthSessionIssuer sessions,
        IAuditLogService auditLog,
        IOptions<AuthOptions> options,
        ILogger<CentralLoginHandler> logger,
        ITransactionHooks hooks)
    {
        _context = context;
        _httpContextAccessor = httpContextAccessor;
        _httpClients = httpClients;
        _sessions = sessions;
        _auditLog = auditLog;
        _options = options.Value;
        _logger = logger;
        _hooks = hooks;
    }

    public async ValueTask<CentralLoginResponse> Handle(CentralLoginCommand command, CancellationToken cancellationToken)
    {
        var http = _httpContextAccessor.HttpContext ?? throw new InvalidOperationException("No hay una petición HTTP activa.");
        http.Response.Headers["Referrer-Policy"] = "no-referrer";

        var central = _options.LoginControl;
        if (!central.IsConfigured) return Fail(ErrorNotConfigured);

        // Paso 1: ticket preliminar -> confirmar el navegador en LoginControl con un state nuestro.
        if (command.Code is null && command.Ticket is not null)
        {
            if (!Secret().IsMatch(command.Ticket)) return Fail(ErrorFailed);
            var state = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
            http.Response.Cookies.Append(StateCookie, state, StateCookieOptions(DateTimeOffset.UtcNow.Add(StateLifetime)));
            var authorize = QueryHelpers.AddQueryString(
                $"{central.BaseUrl.TrimEnd('/')}/api/modules/authorize",
                new Dictionary<string, string?> { ["ticket"] = command.Ticket, ["state"] = state });
            return new CentralLoginResponse(authorize);
        }

        // Paso 2: code + state. La correlación se elimina antes de canjear, coincida o no.
        var expected = http.Request.Cookies[StateCookie];
        http.Response.Cookies.Delete(StateCookie, StateCookieOptions(null));
        if (command.Code is null || command.State is null || expected is null || !Secret().IsMatch(command.Code)
            || !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected), Encoding.ASCII.GetBytes(command.State)))
            return Fail(ErrorFailed);

        var (identity, forbidden) = await ExchangeAsync(central, command.Code, cancellationToken);
        // 403 = módulo deshabilitado o persona sin asignación vigente; lo demás (400/401/409, red) = reintentar desde LoginControl.
        if (identity is null) return Fail(forbidden ? ErrorNoAccess : ErrorFailed);

        var subject = identity.Id.ToString();
        var link = await _context.UserExternalLogins
            .Include(l => l.User).ThenInclude(u => u.Role)
            .FirstOrDefaultAsync(l => l.Provider == Provider && l.Subject == subject, cancellationToken);

        var user = link?.User;
        if (user is null)
        {
            var emails = new[] { identity.GoogleEmail, identity.MicrosoftEmail }
                .Where(e => !string.IsNullOrWhiteSpace(e)).Select(e => e!.Trim().ToLowerInvariant()).Distinct().ToList();
            var candidates = await _context.AppUsers.Include(u => u.Role)
                .Where(u => !u.IsDeleted && u.Status == "activo" && emails.Contains(u.Email.ToLower()))
                .Take(2)
                .ToListAsync(cancellationToken);
            // Ninguno o ambiguo (Google y Microsoft apuntan a cuentas distintas): no se adivina.
            if (candidates.Count != 1)
            {
                _logger.LogInformation("LoginControl sin cuenta vinculable ({Count} coincidencias)", candidates.Count);
                return Fail(ErrorNoAccess);
            }
            user = candidates[0];
            // La cuenta ya está ligada a otra identidad de LoginControl: no se reemplaza en silencio.
            if (await _context.UserExternalLogins.AnyAsync(l => l.UserId == user.UserId && l.Provider == Provider, cancellationToken))
                return Fail(ErrorNoAccess);

            var newLink = new UserExternalLogin
            {
                UserId = user.UserId,
                Provider = Provider,
                Subject = subject,
                Email = user.Email,
                LinkedAt = DateTime.UtcNow,
            };
            _context.UserExternalLogins.Add(newLink);
            await _context.SaveChangesAsync(cancellationToken);
            await _auditLog.LogAsync(
                "user_external_logins", newLink.UserExternalLoginId, "INSERT", null,
                new { newLink.UserId, newLink.Provider, newLink.Subject, newLink.Email }, cancellationToken);
        }

        if (user.IsDeleted || user.Status != "activo") return Fail(ErrorNoAccess);

        var session = await _sessions.IssueAsync(user, familyId: null, cancellationToken);
        // Cookies solo con la sesión ya confirmada (TransactionBehavior es dueño de la transacción).
        _hooks.OnCommit(() =>
        {
            _sessions.WriteCookies(session);
            return Task.CompletedTask;
        });
        return new CentralLoginResponse(SpaUrl("/"));
    }

    private async Task<(CentralIdentity? Identity, bool Forbidden)> ExchangeAsync(AuthOptions.LoginControlOptions central, string code, CancellationToken cancellationToken)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(ExchangeTimeout);
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{central.BaseUrl.TrimEnd('/')}/api/modules/exchange")
            {
                Content = JsonContent.Create(new { moduleId = Guid.Parse(central.ModuleId), code }),
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", central.ApiKey);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            using var response = await _httpClients.CreateClient(nameof(CentralLoginHandler)).SendAsync(request, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("LoginControl rechazó el canje ({Status})", (int)response.StatusCode);
                return (null, response.StatusCode == System.Net.HttpStatusCode.Forbidden);
            }
            var body = await response.Content.ReadFromJsonAsync<ExchangeResponse>(cancellationToken: timeout.Token);
            return (body?.User is { Id: var id } u && id != Guid.Empty ? u : null, false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or NotSupportedException)
        {
            // Sin detalles al navegador: el canje falló y punto.
            _logger.LogWarning("No se pudo canjear el código con LoginControl: {Error}", ex.GetType().Name);
            return (null, false);
        }
    }

    private CookieOptions StateCookieOptions(DateTimeOffset? expires) => new()
    {
        HttpOnly = true,
        Secure = _options.CookieSecure,
        SameSite = SameSiteMode.Lax,
        Path = CookiePath,
        Expires = expires,
        IsEssential = true,
    };

    private CentralLoginResponse Fail(string code) => new(SpaUrl($"/login?error={code}"));

    private string SpaUrl(string path) => $"{_options.SpaBaseUrl.TrimEnd('/')}{path}";

    // ticket y code de LoginControl: 32 bytes en hexadecimal (64 caracteres).
    [GeneratedRegex("^[0-9a-fA-F]{64}$")]
    private static partial Regex Secret();

    private sealed record ExchangeResponse(CentralIdentity? User);

    private sealed record CentralIdentity(
        Guid Id, string? FirstNames, string? PaternalLastName, string? MaternalLastName, string? GoogleEmail, string? MicrosoftEmail);
}
