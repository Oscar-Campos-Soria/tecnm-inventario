using System.Net;

namespace TecnmInventario.Api.Tests.Integration;

// GET /api/users?permission=: el selector de técnicos lista a quien tiene el permiso por rol
// o por delegación vigente (ni vencida ni retirada). HTTP + PostgreSQL. Datos ficticios.
[Trait("Category", "Integration")]
public sealed class UsersPermissionFilterTests : MaintenanceTestBase
{
    public UsersPermissionFilterTests(PostgresContainerFixture fixture)
        : base(fixture) { }

    [DockerFact]
    public async Task PorPermiso_IncluyeRolYDelegacionVigente_ExcluyeVencidaYRetirada()
    {
        await using var env = await CreateEnvAsync();
        var (_, tecnico) = await env.CreateUserAsync("upf_tecnico", "TECNICO");
        var (_, delegado) = await env.CreateUserAsync("upf_delegado", "USUARIO_GENERAL");
        var (_, vencido) = await env.CreateUserAsync("upf_vencido", "USUARIO_GENERAL");
        var (_, retirado) = await env.CreateUserAsync("upf_retirado", "USUARIO_GENERAL");
        var (_, sinNada) = await env.CreateUserAsync("upf_sinnada", "USUARIO_GENERAL");

        await env.Db.ExecuteAsync($"""
            INSERT INTO inventario.user_permission_grants (user_id, permission_id, expires_at, is_deleted)
            SELECT u, p.permission_id, e, d
            FROM inventario.permissions p,
                 (VALUES ({delegado}, NULL::timestamptz, false),
                         ({vencido}, now() - interval '1 day', false),
                         ({retirado}, NULL::timestamptz, true)) AS g(u, e, d)
            WHERE p.code = 'incidents.resolve'
            """);

        var response = await env.SendAsync(HttpMethod.Get, "/api/users?permission=incidents.resolve&search=upf_");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var ids = (await MaintenanceEnv.ReadAsync(response)).EnumerateArray()
            .Select(u => u.GetProperty("userId").GetInt64()).ToHashSet();

        Assert.Contains(tecnico, ids);
        Assert.Contains(delegado, ids);
        Assert.DoesNotContain(vencido, ids);
        Assert.DoesNotContain(retirado, ids);
        Assert.DoesNotContain(sinNada, ids);
    }
}
