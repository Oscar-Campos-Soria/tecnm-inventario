using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using TecnmInventario.Api.Common.Authorization;
using TecnmInventario.Api.Common.Behaviors;
using TecnmInventario.Api.Common.Errors;
using TecnmInventario.Api.Core.Entities;
using TecnmInventario.Api.Data;
using TecnmInventario.Api.Features.Users.GrantPermission;

namespace TecnmInventario.Api.Tests;

// Delegación de permisos: rol + delegaciones vigentes; nunca permisos de administración.
public class PermissionGrantsTests
{
    private const long Juan = 2, Otro = 3;

    private static TecnmInventarioDbContext Seed()
    {
        var context = TestDb.Create();
        var now = DateTime.UtcNow;
        Permission P(long id, string code) => new() { PermissionId = id, Code = code, Name = code, CreatedAt = now, UpdatedAt = now, Version = 1 };
        var ticketsCreate = P(1, "tickets.create");
        var general = new Role { RoleId = 4, Code = "USUARIO_GENERAL", Name = "Usuario", CreatedAt = now, UpdatedAt = now, Version = 1 };
        general.Permissions.Add(ticketsCreate);
        context.AddRange(
            ticketsCreate, P(2, "tickets.manage"), P(3, "users.manage"), P(4, "reports.view"), general,
            User(Juan, "juan"), User(Otro, "otro"));
        context.SaveChanges();
        return context;

        AppUser User(long id, string username) => new()
        {
            UserId = id, Username = username, Email = $"{username}@test.local", PasswordHash = "x",
            FirstName = username, LastName = "Prueba", RoleId = 4, Status = "activo", CreatedAt = now, UpdatedAt = now, Version = 1
        };
    }

    private static Task<GrantPermissionResponse> Grant(TecnmInventarioDbContext context, string code, RecordingAuditLogService? audit = null)
        => new GrantPermissionHandler(context, audit ?? new RecordingAuditLogService(), new RolePermissionService(context, new MemoryCache(new MemoryCacheOptions())),
                new TransactionHooks(NullLogger<TransactionHooks>.Instance), new FakeCurrentUser())
            .Handle(new GrantPermissionCommand(Juan, code, null, "Suplencia"), default).AsTask();

    // Caché nueva en cada consulta: los hooks de commit no corren fuera del TransactionBehavior.
    private static Task<bool> Can(TecnmInventarioDbContext context, long userId, string code)
        => new RolePermissionService(context, new MemoryCache(new MemoryCacheOptions()))
            .UserHasPermissionAsync(userId, "USUARIO_GENERAL", code, default);

    [Fact]
    public async Task Delegar_da_el_permiso_solo_a_ese_usuario_y_queda_en_auditoria()
    {
        using var context = Seed();
        var audit = new RecordingAuditLogService();
        await Grant(context, "tickets.manage", audit);

        Assert.True(await Can(context, Juan, "tickets.manage"));
        Assert.False(await Can(context, Otro, "tickets.manage"));
        Assert.True(await Can(context, Juan, "tickets.create")); // lo del rol sigue igual
        var entry = Assert.Single(audit.Entries);
        Assert.Equal(("user_permission_grants", "INSERT"), (entry.TableName, entry.Action));
        Assert.Equal(1, context.UserPermissionGrants.Single().CreatedBy); // quien delega
    }

    [Fact]
    public async Task No_se_delegan_permisos_de_administracion_ni_los_que_ya_da_el_rol_ni_repetidos()
    {
        using var context = Seed();
        await Assert.ThrowsAsync<BusinessRuleViolationException>(() => Grant(context, "users.manage"));
        await Assert.ThrowsAsync<BusinessRuleViolationException>(() => Grant(context, "tickets.create"));
        await Grant(context, "reports.view");
        await Assert.ThrowsAsync<BusinessRuleViolationException>(() => Grant(context, "reports.view"));
    }

    [Fact]
    public async Task Vencida_o_de_administracion_insertada_a_mano_no_cuenta()
    {
        using var context = Seed();
        var now = DateTime.UtcNow;
        context.UserPermissionGrants.AddRange(
            new UserPermissionGrant { UserId = Juan, PermissionId = 4, ExpiresAt = now.AddMinutes(-1), CreatedAt = now, UpdatedAt = now, Version = 1 },
            new UserPermissionGrant { UserId = Juan, PermissionId = 3, CreatedAt = now, UpdatedAt = now, Version = 1 },
            new UserPermissionGrant { UserId = Juan, PermissionId = 2, ExpiresAt = now.AddDays(1), CreatedAt = now, UpdatedAt = now, Version = 1 });
        context.SaveChanges();

        Assert.False(await Can(context, Juan, "reports.view"));
        Assert.False(await Can(context, Juan, "users.manage"));
        Assert.True(await Can(context, Juan, "tickets.manage"));
    }
}
