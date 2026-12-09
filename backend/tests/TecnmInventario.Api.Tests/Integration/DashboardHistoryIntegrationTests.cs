using Microsoft.Extensions.Caching.Memory;
using TecnmInventario.Api.Common.Domain;
using TecnmInventario.Api.Common.Pdf;
using TecnmInventario.Api.Modules.Dashboard;

namespace TecnmInventario.Api.Tests.Integration;

/// <summary>Serie mensual del panel sobre PostgreSQL real: meses completos, conteo por mes local y sin borrados.</summary>
[Trait("Category", "Integration")]
public sealed class DashboardHistoryIntegrationTests : PostgresTestBase
{
    public DashboardHistoryIntegrationTests(PostgresContainerFixture fixture)
        : base(fixture)
    {
    }

    [DockerFact]
    public async Task Historial_cuenta_altas_por_mes_y_omite_lo_borrado()
    {
        await using var db = await CreateDatabaseAsync();
        using var h = await AssetFlowsHarness.CreatePostgresAsync(db);
        var nowLocal = PdfLayout.MexicoTime(DateTime.UtcNow);
        var thisMonth = nowLocal.ToString("yyyy-MM");
        var twoAgo = new DateOnly(nowLocal.Year, nowLocal.Month, 15).AddMonths(-2);

        var baseline = await Run(h, 3);
        var recent = h.AddAsset(AssetStatusCodes.Disponible);
        var old = h.AddAsset(AssetStatusCodes.Disponible);
        var deleted = h.AddAsset(AssetStatusCodes.Disponible);
        await db.ExecuteAsync($"UPDATE inventario.assets SET created_at = '{twoAgo:yyyy-MM-dd}T18:00:00Z' WHERE asset_id = {old.AssetId}");
        await db.ExecuteAsync($"UPDATE inventario.assets SET is_deleted = true, deleted_at = now() WHERE asset_id = {deleted.AssetId}");

        var result = await Run(h, 3);

        Assert.Equal(3, result.Months.Count);
        Assert.Equal(thisMonth, result.Months[^1].Month);
        Assert.Equal(twoAgo.ToString("yyyy-MM"), result.Months[0].Month);
        Assert.Equal(baseline.Months[^1].AssetsCreated + 1, result.Months[^1].AssetsCreated);
        Assert.Equal(baseline.Months[0].AssetsCreated + 1, result.Months[0].AssetsCreated);
        Assert.NotEqual(recent.AssetId, old.AssetId);
    }

    // Caché nueva en cada llamada: el handler cachea 60 s.
    private static async Task<GetDashboardHistoryResponse> Run(AssetFlowsHarness h, int months)
        => await new DashboardService(h.Context, new MemoryCache(new MemoryCacheOptions()), TimeProvider.System, null!, TestRunners.NoValidators, TestRunners.Inline)
            .GetDashboardHistoryAsync(new GetDashboardHistoryQuery(months), default);
}
