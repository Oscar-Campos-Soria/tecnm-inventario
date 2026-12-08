namespace TecnmInventario.Api.Common.Security;

/// <summary>
/// Sesión por cookies y LoginControl (sección "Auth"). La ApiKey va en user-secrets o variables de entorno.
/// </summary>
public class AuthOptions
{
    public const string SectionName = "Auth";

    /// <summary>Origen de la SPA, destino de la redirección tras el inicio de sesión.</summary>
    public string SpaBaseUrl { get; set; } = string.Empty;

    public int RefreshTokenDays { get; set; } = 7;

    /// <summary>
    /// Segundos durante los que reusar un refresh recién rotado se trata como
    /// carrera entre pestañas y no como robo (que revoca toda la familia).
    /// </summary>
    public int RefreshReuseGraceSeconds { get; set; } = 5;

    /// <summary>Flag Secure de las cookies; solo se desactiva en Development (HTTP).</summary>
    public bool CookieSecure { get; set; } = true;

    /// <summary>
    /// Dominios de correo (exactos, sin "@") con los que una identidad de
    /// LoginControl puede entrar. Vacío = ninguno.
    /// Los valores reales van en user-secrets o variables de entorno.
    /// </summary>
    public string[] AllowedEmailDomains
    {
        get => _allowedEmailDomains;
        set => _allowedEmailDomains = SplitList(value);
    }

    private string[] _allowedEmailDomains = [];

    /// <summary>
    /// Correos (exactos, en minúsculas) que reciben el rol ADMIN en cada login por LoginControl; cualquier otro
    /// correo recibe USUARIO_GENERAL. Los valores reales van en variables de entorno, no en appsettings.
    /// </summary>
    public string[] AdminEmails
    {
        get => _adminEmails;
        // Acepta también una lista separada por comas (variable ADMIN_EMAILS → Auth__AdminEmails): trim y minúsculas.
        set => _adminEmails = SplitList(value);
    }

    private string[] _adminEmails = [];

    private static string[] SplitList(string[] values) => values
        .SelectMany(v => (v ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        .Select(v => v.ToLowerInvariant()).Distinct().ToArray();

    public LoginControlOptions LoginControl { get; set; } = new();

    /// <summary>
    /// Inicio de sesión central del TecNM (LoginControl): el inventario es un módulo receptor.
    /// ModuleId y ApiKey los entrega el superadmin al registrar el módulo; ApiKey va en user-secrets o variables de entorno.
    /// </summary>
    public sealed class LoginControlOptions
    {
        /// <summary>Origen HTTPS público de LoginControl, p. ej. https://login.tecnm.mx.</summary>
        public string BaseUrl { get; set; } = string.Empty;
        public string ModuleId { get; set; } = string.Empty;
        public string ApiKey { get; set; } = string.Empty;

        /// <summary>
        /// SOLO Development: el propio backend finge ser LoginControl (/api/modules/*) para entrar sin el real.
        /// SecurityStartupValidator impide arrancar con esto fuera de Development.
        /// </summary>
        public bool DevStub { get; set; }

        /// <summary>Solo con DevStub: correo que la pantalla de login ofrece para entrar de prueba como ADMIN (debe estar en AdminEmails).</summary>
        public string DevAdminEmail { get; set; } = string.Empty;

        /// <summary>Solo con DevStub: correo de un dominio permitido que NO está en AdminEmails (entra como USUARIO_GENERAL).</summary>
        public string DevUserEmail { get; set; } = string.Empty;

        public bool IsConfigured =>
            Uri.TryCreate(BaseUrl, UriKind.Absolute, out _) && Guid.TryParse(ModuleId, out _) && !string.IsNullOrWhiteSpace(ApiKey);
    }
}
