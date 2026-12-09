using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Common.Audit;
using TecnmInventario.Api.Common.Domain;
using TecnmInventario.Api.Core.Entities;
using TecnmInventario.Api.Data;

namespace TecnmInventario.Api.Modules.Auth;

/// <summary>Lógica de cuentas ligadas a LoginControl compartida por el login (alta automática) y el alta previa de un admin.</summary>
public static partial class CentralAccounts
{
    public const string GeneralRole = "USUARIO_GENERAL";

    public static bool IsAllowedEmailDomain(IEnumerable<string> allowedDomains, string email)
    {
        var at = email.LastIndexOf('@');
        if (at < 0) return false;
        var domain = email[(at + 1)..].Trim().ToLowerInvariant();
        return allowedDomains.Any(d =>
            string.Equals(d?.Trim().TrimStart('@').ToLowerInvariant(), domain, StringComparison.Ordinal));
    }

    /// <summary>
    /// Crea app_user (sso, sin contraseña, USUARIO_GENERAL, activo) + vínculo logincontrol y los audita (INSERT).
    /// Devuelve null si el usuario derivado del correo no es válido, hay una cuenta inactiva/borrada con ese
    /// correo o usuario, o falta el rol. Una carrera con los índices únicos lanza DbUpdateException (23505).
    /// </summary>
    public static async Task<AppUser?> CreateAsync(
        TecnmInventarioDbContext context, IAuditLogService auditLog, ILogger logger,
        string? firstNames, string? paternalLastName, string email, List<string> emails, string subject,
        CancellationToken cancellationToken)
    {
        // Una cuenta inactiva o borrada con ese correo, o con el usuario que se derivaría, no se
        // "revive" con un alta nueva: la reactiva un administrador. Misma respuesta genérica.
        var baseName = UsernameBase(email);
        // Sin acentos ni símbolos y dentro de la columna.
        // No se "limpia" ni se recorta: un username distinto del correo confundiría a quien lo administra.
        if (!IsValidUsername(baseName))
        {
            logger.LogInformation("Alta automática rechazada: el usuario derivado del correo no cumple el formato");
            return null;
        }

        var blocked = await context.AppUsers.IgnoreQueryFilters(["SoftDelete"])
            .AnyAsync(u => (u.IsDeleted || u.Status != "activo")
                && (emails.Contains(u.Email.ToLower()) || u.Username.ToLower() == baseName), cancellationToken);
        if (blocked)
        {
            logger.LogInformation("Alta automática rechazada: existe una cuenta inactiva o borrada con ese correo o usuario");
            return null;
        }

        var role = await context.Roles.FirstOrDefaultAsync(r => r.Code == GeneralRole && !r.IsDeleted, cancellationToken);
        if (role is null)
        {
            logger.LogError("Alta automática: no existe el rol USUARIO_GENERAL");
            return null;
        }

        var username = await UniqueUsernameAsync(context, baseName, cancellationToken);
        if (!IsValidUsername(username))
        {
            // El sufijo de desempate lo sacó de la columna.
            logger.LogInformation("Alta automática rechazada: el usuario con sufijo excede la longitud de la columna");
            return null;
        }

        var user = new AppUser
        {
            Username = username,
            Email = email,
            PasswordHash = null,
            AuthSource = "sso",
            FirstName = Trim(firstNames, 100) ?? email,
            LastName = Trim(paternalLastName, 100) ?? string.Empty,
            RoleId = role.RoleId,
            Status = "activo",
        };
        context.AppUsers.Add(user);

        var newLink = new UserExternalLogin
        {
            User = user,
            Provider = AuthService.Provider,
            Subject = subject,
            Email = email,
            LinkedAt = DateTime.UtcNow,
        };
        context.UserExternalLogins.Add(newLink);

        await context.SaveChangesAsync(cancellationToken);

        await auditLog.LogAsync("app_users", user.UserId, "INSERT", null,
            new { user.Username, user.Email, user.RoleId, user.AuthSource }, cancellationToken);
        await auditLog.LogAsync("user_external_logins", newLink.UserExternalLoginId, "INSERT", null,
            new { newLink.UserId, newLink.Provider, newLink.Subject, newLink.Email }, cancellationToken);

        user.Role = role;
        logger.LogInformation("Alta por LoginControl: user_id {UserId}", user.UserId);
        return user;
    }

    private static string UsernameBase(string email)
    {
        var at = email.IndexOf('@');
        return (at > 0 ? email[..at] : email).ToLowerInvariant();
    }

    private static bool IsValidUsername(string username)
        => username.Length is > 0 and <= DbFieldLengths.Users.Username
            && UsernameFormat().IsMatch(username);

    // Incluye las cuentas borradas: su username sigue ocupando el índice único.
    private static async Task<string> UniqueUsernameAsync(TecnmInventarioDbContext context, string baseName, CancellationToken cancellationToken)
    {
        var candidate = baseName;
        for (var i = 1; await context.AppUsers.IgnoreQueryFilters(["SoftDelete"])
                 .AnyAsync(u => u.Username.ToLower() == candidate, cancellationToken); i++)
            candidate = $"{baseName}{i}";
        return candidate;
    }

    private static string? Trim(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        value = value.Trim();
        return value.Length > max ? value[..max] : value;
    }

    // Solo ASCII sin espacios, y cabe en la columna.
    [GeneratedRegex("^[a-z0-9._-]+$", RegexOptions.CultureInvariant)]
    private static partial Regex UsernameFormat();
}
