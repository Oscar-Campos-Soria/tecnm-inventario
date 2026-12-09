using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TecnmInventario.Api.Common.Audit;
using TecnmInventario.Api.Common.Authorization;
using TecnmInventario.Api.Common.Behaviors;
using TecnmInventario.Api.Common.Errors;
using TecnmInventario.Api.Common.Security;
using TecnmInventario.Api.Core.Entities;
using TecnmInventario.Api.Data;
using TecnmInventario.Api.Modules.Auth;

namespace TecnmInventario.Api.Modules.Users;

public sealed class UsersService
{
    private readonly TecnmInventarioDbContext _context;
    private readonly IRolePermissionService _rolePermissions;
    private readonly IValidationRunner _validation;
    private readonly ITransactionRunner _transactions;
    private readonly LoginControlDirectoryClient _directory;
    private readonly IAuditLogService _auditLog;
    private readonly AuthOptions _auth;
    private readonly ILogger<UsersService> _logger;

    public UsersService(
        TecnmInventarioDbContext context,
        IRolePermissionService rolePermissions,
        IValidationRunner validation,
        ITransactionRunner transactions,
        LoginControlDirectoryClient directory,
        IAuditLogService auditLog,
        IOptions<AuthOptions> auth,
        ILogger<UsersService> logger)
    {
        _context = context;
        _rolePermissions = rolePermissions;
        _validation = validation;
        _transactions = transactions;
        _directory = directory;
        _auditLog = auditLog;
        _auth = auth.Value;
        _logger = logger;
    }

    
    public async Task<IReadOnlyList<GetUsersResponse>> GetUsersAsync(
        GetUsersQuery query, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(query, cancellationToken);
        var search = (query.Search ?? "").Trim();
        var roles = query.RoleCodes?.Select(r => r.Trim().ToUpperInvariant()).Where(r => r != "").ToArray() ?? [];

        var users = _context.AppUsers.Where(u => !u.IsDeleted && u.Status == "activo");
        if (roles.Length > 0)
        {
            users = users.Where(u => roles.Contains(u.Role.Code));
        }

        var permission = query.Permission?.Trim();
        if (!string.IsNullOrEmpty(permission))
        {
            // Roles con el permiso (misma caché que la autorización).
            var permittedRoles = new List<string>();
            var roleCodes = await _context.Roles.Where(r => !r.IsDeleted).Select(r => r.Code).ToListAsync(cancellationToken);
            foreach (var code in roleCodes)
            {
                if (await _rolePermissions.HasPermissionAsync(code, permission, cancellationToken)) permittedRoles.Add(code);
            }

            users = users.Where(u => !u.Role.IsDeleted && permittedRoles.Contains(u.Role.Code));
        }

        // Selector para asignaciones: solo usuarios activos, top 50.
        // ILike para búsqueda insensible a mayúsculas en PostgreSQL.
        return await users
            .Where(u => search == "" ||
                EF.Functions.ILike(u.Username, $"%{search}%") ||
                EF.Functions.ILike(u.FirstName, $"%{search}%") ||
                EF.Functions.ILike(u.LastName, $"%{search}%"))
            .OrderBy(u => u.Username)
            .Take(50)
            .Select(u => new GetUsersResponse(
                u.UserId,
                u.Username,
                u.FirstName,
                u.LastName,
                u.Role.Code,
                u.Status))
            .ToListAsync(cancellationToken);
    
    }


    // Correos de la persona que pasan la regla de dominio del login (Google primero), normalizados.
    private List<string> AllowedEmails(CentralPerson p) => new[] { p.GoogleEmail, p.MicrosoftEmail }
        .Where(e => !string.IsNullOrWhiteSpace(e)).Select(e => e!.Trim().ToLowerInvariant()).Distinct()
        .Where(e => CentralAccounts.IsAllowedEmailDomain(_auth.AllowedEmailDomains, e)).ToList();

    private static string FullName(CentralPerson p)
        => string.Join(' ', new[] { p.FirstNames, p.PaternalLastName, p.MaternalLastName }
            .Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s!.Trim()));

    /// <summary>Busca personas en LoginControl para darlas de alta antes de su primer login.</summary>
    public async Task<IReadOnlyList<DirectoryUserResponse>> SearchDirectoryAsync(
        SearchDirectoryQuery query, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(query, cancellationToken);
        var people = (await _directory.SearchAsync(query.Q!, cancellationToken))
            .Select(p => (Person: p, Emails: AllowedEmails(p))).Where(x => x.Emails.Count > 0).ToList();
        if (people.Count == 0) return [];

        var subjects = people.Select(x => x.Person.Id.ToString()).ToList();
        var linked = await _context.UserExternalLogins
            .Where(l => l.Provider == AuthService.Provider && subjects.Contains(l.Subject) && !l.User.IsDeleted)
            .Select(l => new { l.Subject, l.UserId }).ToListAsync(cancellationToken);
        var allEmails = people.SelectMany(x => x.Emails).ToList();
        var byEmail = await _context.AppUsers
            .Where(u => !u.IsDeleted && u.Status == "activo" && allEmails.Contains(u.Email.ToLower()))
            .Select(u => new { u.UserId, Email = u.Email.ToLower() }).ToListAsync(cancellationToken);

        return people.Select(x =>
        {
            long? local = linked.FirstOrDefault(l => l.Subject == x.Person.Id.ToString())?.UserId
                ?? byEmail.FirstOrDefault(u => x.Emails.Contains(u.Email))?.UserId;
            return new DirectoryUserResponse(
                x.Person.Id, FullName(x.Person), x.Emails[0], x.Person.Student?.EnrollmentNumber,
                x.Person.Student?.CareerName, x.Person.Student?.Semester, local);
        }).ToList();
    }

    /// <summary>Alta explícita (idempotente) de una persona de LoginControl como usuario del inventario.</summary>
    public async Task<ImportDirectoryUserResponse> ImportDirectoryUserAsync(
        ImportDirectoryUserCommand command, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(command, cancellationToken);
        var subject = command.CentralUserId.ToString();

        async Task<ImportDirectoryUserResponse?> ExistingAsync()
        {
            var link = await _context.UserExternalLogins.Include(l => l.User)
                .FirstOrDefaultAsync(l => l.Provider == AuthService.Provider && l.Subject == subject, cancellationToken);
            if (link is null) return null;
            if (link.User.IsDeleted || link.User.Status != "activo")
                throw new BusinessRuleViolationException("La cuenta ligada a esa persona está inactiva o eliminada.");
            return new ImportDirectoryUserResponse(
                link.UserId, $"{link.User.FirstName} {link.User.LastName}".Trim(), link.User.Email, false);
        }

        if (await ExistingAsync() is { } already) return already;

        // Nunca se confía en datos del cliente: se vuelve a pedir la persona a LoginControl.
        var person = await _directory.GetByIdAsync(command.CentralUserId, cancellationToken)
            ?? throw new KeyNotFoundException("La persona no existe en LoginControl.");

        return await _transactions.RunAsync<ImportDirectoryUserResponse>(async () =>
        {
            if (await ExistingAsync() is { } raced) return raced;

            var emails = AllowedEmails(person);
            if (emails.Count == 0)
                throw new BusinessRuleViolationException("La persona no tiene un correo institucional de un dominio permitido.");

            var candidates = await _context.AppUsers
                .Where(u => !u.IsDeleted && u.Status == "activo" && emails.Contains(u.Email.ToLower()))
                .Take(2).ToListAsync(cancellationToken);
            if (candidates.Count > 1)
                throw new BusinessRuleViolationException("Los correos de la persona coinciden con más de una cuenta del inventario.");

            if (candidates.Count == 1)
            {
                var user = candidates[0];
                if (await _context.UserExternalLogins.AnyAsync(l => l.UserId == user.UserId && l.Provider == AuthService.Provider, cancellationToken))
                    throw new BusinessRuleViolationException("La cuenta con ese correo ya está ligada a otra persona de LoginControl.");

                var link = new UserExternalLogin
                {
                    UserId = user.UserId, Provider = AuthService.Provider, Subject = subject,
                    Email = user.Email, LinkedAt = DateTime.UtcNow,
                };
                _context.UserExternalLogins.Add(link);
                await _context.SaveChangesAsync(cancellationToken);
                await _auditLog.LogAsync("user_external_logins", link.UserExternalLoginId, "INSERT", null,
                    new { link.UserId, link.Provider, link.Subject, link.Email }, cancellationToken);
                return new ImportDirectoryUserResponse(user.UserId, $"{user.FirstName} {user.LastName}".Trim(), user.Email, false);
            }

            // Una carrera con los índices únicos sale como 409 (DbUpdateException); al reintentar ya existe el vínculo.
            var created = await CentralAccounts.CreateAsync(_context, _auditLog, _logger,
                person.FirstNames, person.PaternalLastName, emails[0], emails, subject, cancellationToken)
                ?? throw new BusinessRuleViolationException(
                    "No se pudo crear la cuenta: hay una cuenta inactiva o eliminada con ese correo o usuario, o el usuario derivado del correo no es válido.");
            return new ImportDirectoryUserResponse(created.UserId, FullName(person), created.Email, true);
        }, cancellationToken);
    }
}
