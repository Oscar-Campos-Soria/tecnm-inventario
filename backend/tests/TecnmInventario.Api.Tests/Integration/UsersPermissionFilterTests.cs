using System.Net;

namespace TecnmInventario.Api.Tests.Integration;

// GET /api/users?permission=: el selector de técnicos lista a quien tiene el permiso por rol
// del rol (no hay delegaciones). HTTP + PostgreSQL. Datos ficticios.
[Trait("Category", "Integration")]
public sealed class UsersPermissionFilterTests : MaintenanceTestBase
{
    public UsersPermissionFilterTests(PostgresContainerFixture fixture)
        : base(fixture) { }

    [DockerFact]
    public async Task PorPermiso_IncluyeSoloRolesConElPermiso()
    {
        await using var env = await CreateEnvAsync();
        var (_, tecnico) = await env.CreateUserAsync("upf_tecnico", "ADMIN");
        var (_, sinNada) = await env.CreateUserAsync("upf_sinnada", "USUARIO_GENERAL");

        var response = await env.SendAsync(HttpMethod.Get, "/api/users?permission=incidents.resolve&search=upf_");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var ids = (await MaintenanceEnv.ReadAsync(response)).EnumerateArray()
            .Select(u => u.GetProperty("userId").GetInt64()).ToHashSet();

        Assert.Contains(tecnico, ids);
        Assert.DoesNotContain(sinNada, ids);
    }
}
