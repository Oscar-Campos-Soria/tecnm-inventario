using System.Net;
using System.Text.Json;

namespace TecnmInventario.Api.Tests.Integration;

/// <summary>GET /api/dashboard/operations: solo dashboard.view (ADMIN) y refleja los tickets abiertos. HTTP + PostgreSQL real.</summary>
[Trait("Category", "Integration")]
public sealed class DashboardOperationsIntegrationTests : MaintenanceTestBase
{
    public DashboardOperationsIntegrationTests(PostgresContainerFixture fixture)
        : base(fixture) { }

    [DockerFact]
    public async Task Operaciones_UsuarioGeneral_403_Y_Admin_ve_tickets_abiertos_sin_asignar()
    {
        await using var env = await CreateEnvAsync();
        var (token, _) = await env.CreateUserAsync("ops_general", "USUARIO_GENERAL");

        Assert.Equal(HttpStatusCode.Forbidden, (await env.SendAsync(HttpMethod.Get, "/api/dashboard/operations", null, token)).StatusCode);

        var categoryId = await env.Db.ScalarAsync<long>("SELECT ticket_category_id FROM inventario.ticket_categories ORDER BY 1 LIMIT 1");
        var created = await env.PostAsync("/api/tickets", new { categoryId, title = "Sin red en el laboratorio", description = "Prueba" }, token);
        Assert.True(created.IsSuccessStatusCode, await created.Content.ReadAsStringAsync());

        var response = await env.SendAsync(HttpMethod.Get, "/api/dashboard/operations");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var root = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(1, root.GetProperty("openTickets").GetInt32());
        Assert.Equal(1, root.GetProperty("unassignedTickets").GetInt32());
        Assert.Equal(1, root.GetProperty("createdToday").GetInt32());
        Assert.Equal(30, root.GetProperty("trend").GetArrayLength());
        Assert.Equal(1, root.GetProperty("trend")[29].GetProperty("created").GetInt32());
        Assert.Equal("Sin red en el laboratorio", root.GetProperty("oldestOpen")[0].GetProperty("title").GetString());
        Assert.Equal(6, root.GetProperty("ticketsByStatus").GetArrayLength());
    }
}
