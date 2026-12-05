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
using TecnmInventario.Api.Common.Domain;
using TecnmInventario.Api.Common.Errors;
using TecnmInventario.Api.Common.Security;
using TecnmInventario.Api.Core.Entities;
using TecnmInventario.Api.Data;
using TecnmInventario.Api.Features.Auth.Register;
using TecnmInventario.Api.Features.Auth.Shared;

namespace TecnmInventario.Api.Features.Auth.CentralLogin;

/// <summary>
/// Contrato del receptor (LoginControl specs/module-access.spec.md): state propio en cookie HttpOnly/Secure/Lax,
/// comparación en tiempo constante, cookie borrada antes de canjear, canje con API key solo desde el backend.
/// Vincula por user_external_logins (provider "logincontrol", subject = UUID) o, la primera vez, por correo con
/// exactamente un usuario activo, solo si el dominio está en Auth:AllowedEmailDomains y el rol es USUARIO_GENERAL
/// (un rol mayor se liga a mano). Si no coincide con ninguno y el alta automática está activa, crea la cuenta como
/// USUARIO_GENERAL (specs/alta-automatica-logincontrol.design.md): el portero es el 403 del canje, así que solo llega
/// aquí quien el superadmin de LoginControl ya autorizó. El rol alto nunca sale de aquí.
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

    // Único rol que se liga o se crea solo. Cualquier otro se vincula a mano.
    private const string LinkableRole = "USUARIO_GENERAL";
    private const string UniqueViolation = "23505";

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
            // Solo correos de los dominios institucionales (Auth:AllowedEmailDomains, igualdad exacta).
            // Sin dominios configurados nadie se liga por correo: falla cerrado.
            var emails = new[] { identity.GoogleEmail, identity.MicrosoftEmail }
                .Where(e => !string.IsNullOrWhiteSpace(e)).Select(e => e!.Trim().ToLowerInvariant()).Distinct()
                .Where(IsAllowedEmailDomain).ToList();
            if (emails.Count == 0)
            {
                _logger.LogInformation("LoginControl sin correo de un dominio permitido");
                return Fail(ErrorNoAccess);
            }

            var candidates = await _context.AppUsers.Include(u => u.Role)
                .Where(u => !u.IsDeleted && u.Status == "activo" && emails.Contains(u.Email.ToLower()))
                .Take(2)
                .ToListAsync(cancellationToken);
            // Ambiguo (Google y Microsoft apuntan a cuentas distintas): no se adivina ni se crea.
            if (candidates.Count > 1)
            {
                _logger.LogInformation("LoginControl con correo ambiguo ({Count} coincidencias)", candidates.Count);
                return Fail(ErrorNoAccess);
            }

            // Una cuenta con rol mayor (ADMIN, TECNICO, RESPONSABLE_AREA...) nunca se liga por correo: lo
            // hace un administrador a mano. Misma respuesta que "sin cuenta", sin revelar que existe.
            if (candidates.Count == 1 && candidates[0].Role.Code != LinkableRole)
            {
                _logger.LogWarning("LoginControl: vínculo por correo rechazado para user_id {UserId} (rol no vinculable)", candidates[0].UserId);
                return Fail(ErrorNoAccess);
            }

            if (candidates.Count == 0)
            {
                // Nuevo: alta automática como USUARIO_GENERAL, si está activa y el dominio es institucional.
                user = await AutoProvisionAsync(central, identity, emails, subject, cancellationToken);
                if (user is null) return Fail(ErrorNoAccess);
            }
            else
            {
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

    // Crea la cuenta del primer ingreso como USUARIO_GENERAL (nunca un rol mayor). Devuelve null si el alta
    // automática está apagada, no hay correo usable o el dominio no es institucional.
    private async Task<AppUser?> AutoProvisionAsync(
        AuthOptions.LoginControlOptions central, CentralIdentity identity, List<string> emails, string subject, CancellationToken cancellationToken)
    {
        if (!central.AutoProvision) return null;
        // Prefiere el correo de Microsoft; ambos ya vienen normalizados en 'emails'.
        var email = (identity.MicrosoftEmail ?? identity.GoogleEmail)?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(email) || !emails.Contains(email)) email = emails.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(email) || !IsAllowedEmailDomain(email)) return null;

        // Una cuenta inactiva o borrada con ese correo, o con el usuario que se derivaría, no se
        // "revive" con un alta nueva: la reactiva un administrador. Misma respuesta genérica.
        var baseName = UsernameBase(email);
        // Mismas reglas que el alta manual (RegisterValidator): sin acentos ni símbolos y dentro de la columna.
        // No se "limpia" ni se recorta: un username distinto del correo confundiría a quien lo administra.
        if (!IsValidUsername(baseName))
        {
            _logger.LogInformation("Alta automática rechazada: el usuario derivado del correo no cumple el formato");
            return null;
        }

        var blocked = await _context.AppUsers.IgnoreQueryFilters(["SoftDelete"])
            .AnyAsync(u => (u.IsDeleted || u.Status != "activo")
                && (emails.Contains(u.Email.ToLower()) || u.Username.ToLower() == baseName), cancellationToken);
        if (blocked)
        {
            _logger.LogInformation("Alta automática rechazada: existe una cuenta inactiva o borrada con ese correo o usuario");
            return null;
        }

        var role = await _context.Roles.FirstOrDefaultAsync(r => r.Code == LinkableRole && !r.IsDeleted, cancellationToken);
        if (role is null)
        {
            _logger.LogError("Alta automática: no existe el rol USUARIO_GENERAL");
            return null;
        }

        var username = await UniqueUsernameAsync(baseName, cancellationToken);
        if (!IsValidUsername(username))
        {
            // El sufijo de desempate lo sacó de la columna.
            _logger.LogInformation("Alta automática rechazada: el usuario con sufijo excede la longitud de la columna");
            return null;
        }

        var user = new AppUser
        {
            Username = username,
            Email = email,
            PasswordHash = null,
            AuthSource = "sso",
            FirstName = Trim(identity.FirstNames, 100) ?? email,
            LastName = Trim(identity.PaternalLastName, 100) ?? string.Empty,
            RoleId = role.RoleId,
            Status = "activo",
            // El alumno entra directo; el profesor/personal ve una vez la pantalla informativa.
            WelcomeSeen = IsStudentEmail(central, email),
        };
        _context.AppUsers.Add(user);

        var newLink = new UserExternalLogin
        {
            User = user,
            Provider = Provider,
            Subject = subject,
            Email = email,
            LinkedAt = DateTime.UtcNow,
        };
        _context.UserExternalLogins.Add(newLink);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException { SqlState: UniqueViolation })
        {
            // Carrera: otra alta ganó el correo o el usuario. La transacción quedó abortada, así que no se
            // sigue dentro de ella: se lanza para que TransactionBehavior revierta y el middleware redirija
            // con el mismo rechazo genérico. Quien reintente desde LoginControl ya encuentra la cuenta.
            throw new RedirectRejectionException(
                Fail(ErrorNoAccess).RedirectUrl, $"Alta automática en conflicto (probable carrera): {ex.GetType().Name}");
        }

        await _auditLog.LogAsync("app_users", user.UserId, "INSERT", null,
            new { user.Username, user.Email, user.RoleId, user.AuthSource }, cancellationToken);
        await _auditLog.LogAsync("user_external_logins", newLink.UserExternalLoginId, "INSERT", null,
            new { newLink.UserId, newLink.Provider, newLink.Subject, newLink.Email }, cancellationToken);

        user.Role = role;
        _logger.LogInformation("Alta automática por LoginControl: user_id {UserId} como USUARIO_GENERAL", user.UserId);
        return user;
    }

    private static string UsernameBase(string email)
    {
        var at = email.IndexOf('@');
        return (at > 0 ? email[..at] : email).ToLowerInvariant();
    }

    private static bool IsValidUsername(string username)
        => username.Length is > 0 and <= DbFieldLengths.Users.Username
            && RegisterValidator.UsernameFormat.IsMatch(username);

    // Incluye las cuentas borradas: su username sigue ocupando el índice único.
    private async Task<string> UniqueUsernameAsync(string baseName, CancellationToken cancellationToken)
    {
        var candidate = baseName;
        for (var i = 1; await _context.AppUsers.IgnoreQueryFilters(["SoftDelete"])
                 .AnyAsync(u => u.Username.ToLower() == candidate, cancellationToken); i++)
            candidate = $"{baseName}{i}";
        return candidate;
    }

    private bool IsAllowedEmailDomain(string email)
    {
        var at = email.LastIndexOf('@');
        if (at < 0) return false;
        var domain = email[(at + 1)..].Trim().ToLowerInvariant();
        return _options.AllowedEmailDomains.Any(d =>
            string.Equals(d?.Trim().TrimStart('@').ToLowerInvariant(), domain, StringComparison.Ordinal));
    }

    // Decide SOLO si se salta la pantalla informativa, nunca el rol. Patrón vacío = nadie es alumno (todos la ven).
    private static bool IsStudentEmail(AuthOptions.LoginControlOptions central, string email)
    {
        if (string.IsNullOrWhiteSpace(central.StudentEmailPattern)) return false;
        try { return Regex.IsMatch(email, central.StudentEmailPattern, RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(100)); }
        catch (RegexMatchTimeoutException) { return false; }
    }

    private static string? Trim(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        value = value.Trim();
        return value.Length > max ? value[..max] : value;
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
