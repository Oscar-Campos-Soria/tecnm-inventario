using System.Text;

namespace TecnmInventario.Api.Common.Security;

/// <summary>
/// Validaciones de seguridad que deben fallar al arrancar, no en la primera
/// petición: un JWT firmado con una clave débil o cookies sin Secure en
/// producción son configuraciones inseguras que conviene detectar de inmediato.
/// </summary>
public static class SecurityStartupValidator
{
    /// <summary>Mínimo recomendado por RFC 7518 para HMAC-SHA256: 256 bits.</summary>
    public const int MinimumJwtSecretBytes = 32;

    /// <summary>
    /// Fragmentos que delatan un valor de ejemplo o una plantilla copiada sin
    /// sustituir. La comparación es sin distinguir mayúsculas.
    /// </summary>
    public static readonly IReadOnlyList<string> PlaceholderFragments = new[]
    {
        "<",
        "clave-larga",
        "changeme",
        "cambiar",
        "your-secret",
        "tu-secreto",
        "placeholder",
        "secreto-de-ejemplo",
        "example-secret"
    };

    public static void Validate(string? jwtSecret, bool isDevelopment, bool cookieSecure, AuthOptions? authOptions = null)
    {
        ValidateJwtSecret(jwtSecret);
        ValidateCookieSecure(isDevelopment, cookieSecure);
        ValidateExternalProviders(isDevelopment, authOptions ?? new AuthOptions());
    }

    public static void ValidateJwtSecret(string? jwtSecret)
    {
        if (string.IsNullOrWhiteSpace(jwtSecret))
        {
            throw new InvalidOperationException(
                "Falta configurar Jwt:Secret. " +
                "Defínelo con user-secrets: dotnet user-secrets set \"Jwt:Secret\" \"<valor-aleatorio>\" " +
                "o con la variable de entorno Jwt__Secret. Genera uno con: openssl rand -base64 48");
        }

        var normalized = jwtSecret.Trim();

        foreach (var fragment in PlaceholderFragments)
        {
            if (normalized.Contains(fragment, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "Jwt:Secret parece un valor de ejemplo o una plantilla sin sustituir " +
                    $"(contiene '{fragment}'). Genera uno real con: openssl rand -base64 48");
            }
        }

        if (normalized.Length < MinimumJwtSecretBytes ||
            Encoding.UTF8.GetByteCount(normalized) < MinimumJwtSecretBytes)
        {
            throw new InvalidOperationException(
                $"Jwt:Secret es demasiado corto: se requieren al menos {MinimumJwtSecretBytes} bytes UTF-8 " +
                "(256 bits). Genera uno nuevo con: openssl rand -base64 48");
        }
    }

    /// <summary>Fuera de Development, LoginControl (si está configurado) debe usar https y credenciales completas.</summary>
    public static void ValidateExternalProviders(bool isDevelopment, AuthOptions authOptions)
    {
        if (isDevelopment)
        {
            return;
        }

        ValidateLoginControl(authOptions);
    }

    /// <summary>
    /// LoginControl con BaseUrl definido cuenta como configurado: el canje viaja con la API key,
    /// así que exige https, ModuleId y ApiKey, y dominios permitidos (el alta es siempre automática).
    /// </summary>
    private static void ValidateLoginControl(AuthOptions authOptions)
    {
        var central = authOptions.LoginControl;
        if (central.DevStub)
        {
            throw new InvalidOperationException(
                "Auth:LoginControl:DevStub solo puede estar activo en Development: es un LoginControl falso sin autenticación real.");
        }

        if (string.IsNullOrWhiteSpace(central.BaseUrl))
        {
            return;
        }

        if (!Uri.TryCreate(central.BaseUrl.Trim(), UriKind.Absolute, out var baseUri) || baseUri.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidOperationException(
                "Auth:LoginControl:BaseUrl debe ser una URL https absoluta fuera de Development: " +
                "el canje del código viaja con la API key del módulo.");
        }

        if (string.IsNullOrWhiteSpace(central.ModuleId))
        {
            throw new InvalidOperationException(
                "Auth:LoginControl:ModuleId está vacío y Auth:LoginControl:BaseUrl está definido.");
        }

        if (string.IsNullOrWhiteSpace(central.ApiKey))
        {
            throw new InvalidOperationException(
                "Auth:LoginControl:ApiKey está vacía y Auth:LoginControl:BaseUrl está definido: " +
                "defínela por variable de entorno o user-secrets.");
        }

        // El alta es automática y siempre activa: sin dominios nadie podría entrar por primera vez.
        if (!authOptions.AllowedEmailDomains.Any(d => !string.IsNullOrWhiteSpace(d)))
        {
            throw new InvalidOperationException(
                "Auth:AllowedEmailDomains está vacío y Auth:LoginControl:BaseUrl está definido: " +
                "define los dominios institucionales (Auth__AllowedEmailDomains__0=...).");
        }
    }

    /// <summary>
    /// Fuera de Development, AllowedHosts debe listar los nombres reales del
    /// servidor: con "*" (o vacío) se acepta cualquier cabecera Host, y el
    /// inicio de sesión arma la redirect_uri con ella.
    /// </summary>
    public static void ValidateAllowedHosts(bool isDevelopment, string? allowedHosts)
    {
        if (isDevelopment)
        {
            return;
        }

        var hosts = (allowedHosts ?? string.Empty)
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (hosts.Length == 0 || hosts.Contains("*"))
        {
            throw new InvalidOperationException(
                "AllowedHosts no puede ser '*' ni estar vacío fuera de Development: " +
                "define los nombres del servidor separados por ';' (variable de entorno AllowedHosts).");
        }
    }

    public static void ValidateCookieSecure(bool isDevelopment, bool cookieSecure)
    {
        if (!isDevelopment && !cookieSecure)
        {
            throw new InvalidOperationException(
                "Auth:CookieSecure debe ser true fuera de Development: las cookies de sesión " +
                "no pueden viajar por HTTP. Configúralo con Auth__CookieSecure=true (variable de " +
                "entorno) o en appsettings.Production.json, y sirve la API detrás de HTTPS.");
        }
    }
}
