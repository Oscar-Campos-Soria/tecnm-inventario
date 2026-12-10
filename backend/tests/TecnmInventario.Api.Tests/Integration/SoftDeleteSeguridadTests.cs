using System.Net;
using Microsoft.Extensions.Caching.Memory;
using TecnmInventario.Api.Common.Authorization;

namespace TecnmInventario.Api.Tests.Integration;

// Regla 20 en el código de seguridad (antes en Fase4d1UsuariosRolesReproTests, que se borró con la administración
// de usuarios y roles): un técnico, un rol o un permiso dados de baja lógica no cuentan. HTTP + PostgreSQL real.
[Trait("Category", "Integration")]
public sealed class SoftDeleteSeguridadTests : MaintenanceTestBase
{
    public SoftDeleteSeguridadTests(PostgresContainerFixture fixture)
        : base(fixture) { }

    [DockerFact]
    public async Task AsignarIncidente_ATecnicoBorradoLogicamente_400_YNoCambiaNada()
    {
        await using var env = await CreateEnvAsync();
        var (_, technicianId) = await env.CreateUserAsync("sds_tec_borrado", "TECNICO");
        await env.Db.ExecuteAsync($"UPDATE inventario.app_users SET is_deleted = true WHERE user_id = {technicianId}");
        var assetId = await env.InsertAssetAsync("CON_FALLA");
        var incidentId = await env.InsertIncidentAsync(assetId, "ABIERTO");
        var version = await env.IncidentVersionAsync(incidentId);

        var response = await env.SendAsync(HttpMethod.Put, $"/api/incidents/{incidentId}/assignment?expectedVersion={version}",
            new { assignedToUserId = technicianId });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(await env.ScalarOrNullAsync($"SELECT assigned_to FROM inventario.incidents WHERE incident_id = {incidentId}"));
        Assert.Equal(version, await env.IncidentVersionAsync(incidentId));
        Assert.Equal(0, await env.AuditCountAsync("incidents", incidentId, "UPDATE"));
    }

    private static async Task<(string Role, string Permission)> RoleWithPermissionAsync(PostgresDatabase db, string tag)
    {
        var role = $"ZZ_{tag}_{Guid.NewGuid():N}"[..16].ToUpperInvariant();
        var permission = $"zz.{tag}.{Guid.NewGuid():N}"[..24];
        await db.ExecuteAsync($"""
            INSERT INTO inventario.roles (code, name) VALUES ('{role}', 'Rol de prueba');
            INSERT INTO inventario.permissions (code, name) VALUES ('{permission}', 'Permiso de prueba');
            INSERT INTO inventario.role_permissions (role_id, permission_id)
            SELECT r.role_id, p.permission_id FROM inventario.roles r, inventario.permissions p
            WHERE r.code = '{role}' AND p.code = '{permission}';
            """);
        return (role, permission);
    }

    private static async Task<bool> HasPermissionAsync(PostgresDatabase db, string role, string permission)
    {
        await using var context = db.CreateContext();
        // Caché nueva y propia: nada de otra prueba puede dejar la respuesta ya resuelta.
        using var cache = new MemoryCache(new MemoryCacheOptions());
        return await new RolePermissionService(context, cache).HasPermissionAsync(role, permission, CancellationToken.None);
    }

    [DockerFact]
    public async Task Autorizacion_RolBorradoLogicamente_NoOtorgaPermiso()
    {
        await using var db = await CreateDatabaseAsync();
        var (role, permission) = await RoleWithPermissionAsync(db, "rol");
        Assert.True(await HasPermissionAsync(db, role, permission));

        await db.ExecuteAsync($"UPDATE inventario.roles SET is_deleted = true WHERE code = '{role}'");

        Assert.False(await HasPermissionAsync(db, role, permission));
    }

    [DockerFact]
    public async Task Autorizacion_PermisoBorradoLogicamente_NoOtorgaPermiso()
    {
        await using var db = await CreateDatabaseAsync();
        var (role, permission) = await RoleWithPermissionAsync(db, "perm");
        Assert.True(await HasPermissionAsync(db, role, permission));

        await db.ExecuteAsync($"UPDATE inventario.permissions SET is_deleted = true WHERE code = '{permission}'");

        Assert.False(await HasPermissionAsync(db, role, permission));
    }
}
