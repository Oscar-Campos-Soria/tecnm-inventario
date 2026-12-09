using TecnmInventario.Api.Common.Audit;
using TecnmInventario.Api.Common.Domain;
using TecnmInventario.Api.Common.Errors;
using TecnmInventario.Api.Modules.OperatingSystems;

namespace TecnmInventario.Api.Tests.Integration;

/// <summary>
/// Historial de sistema operativo sobre PostgreSQL real: el nuevo deja al anterior como historial
/// (con el índice único parcial ux_current_asset_os_v2 y el mapeo muchos a uno), mismo SO repetido,
/// fecha anterior y activo dado de baja se rechazan, y todo queda auditado.
/// </summary>
[Trait("Category", "Integration")]
public sealed class AssetOsHistoryIntegrationTests : PostgresTestBase
{
    public AssetOsHistoryIntegrationTests(PostgresContainerFixture fixture)
        : base(fixture)
    {
    }

    [DockerFact]
    public async Task Registrar_actualizar_y_consultar_historial_de_sistema_operativo()
    {
        await using var db = await CreateDatabaseAsync();
        using var h = await AssetFlowsHarness.CreatePostgresAsync(db);
        var user = new FakeCurrentUser();
        var register = new OperatingSystemsService(h.Context, user, new AuditLogService(h.Context, user), TestRunners.NoValidators, TestRunners.Inline);
        var asset = h.AddAsset(AssetStatusCodes.Disponible);

        var first = await register.RegisterAssetOsAsync(new RegisterAssetOsCommand(asset.AssetId, " Windows 10 Pro ", "22H2", DateTime.UtcNow.AddYears(-2)), default);
        Assert.Null(first.PreviousAssetOsHistoryId);

        await Assert.ThrowsAsync<BusinessRuleViolationException>(() =>
            register.RegisterAssetOsAsync(new RegisterAssetOsCommand(asset.AssetId, "windows 10 pro", "22H2", null), default));
        await Assert.ThrowsAsync<BusinessRuleViolationException>(() =>
            register.RegisterAssetOsAsync(new RegisterAssetOsCommand(asset.AssetId, "Windows 11 Pro", "24H2", DateTime.UtcNow.AddYears(-3)), default));

        var second = await register.RegisterAssetOsAsync(new RegisterAssetOsCommand(asset.AssetId, "Windows 11 Pro", "24H2", null), default);
        Assert.Equal(first.AssetOsHistoryId, second.PreviousAssetOsHistoryId);

        var query = new OperatingSystemsService(h.Context, null!, null!, TestRunners.NoValidators, TestRunners.Inline);
        var current = Assert.Single(await query.GetAssetOsAsync(new GetAssetOsQuery(asset.AssetId, false), default));
        Assert.Equal(("Windows 11 Pro", "24H2", true), (current.OsName, current.OsVersion, current.IsCurrent));
        var history = await query.GetAssetOsAsync(new GetAssetOsQuery(asset.AssetId, true), default);
        Assert.Equal(2, history.Count);
        Assert.Equal(("Windows 10 Pro", false), (history[1].OsName, history[1].IsCurrent));

        Assert.Equal(1, await db.CountAsync("asset_os_history", $"asset_id = {asset.AssetId} and is_current"));
        Assert.Equal(2, await db.CountAsync("audit_log", "table_name = 'asset_os_history' and action = 'INSERT'"));
        Assert.Equal(1, await db.CountAsync("audit_log", "table_name = 'asset_os_history' and action = 'UPDATE'"));

        var disposed = h.AddAsset(AssetStatusCodes.DadoDeBaja);
        await Assert.ThrowsAsync<BusinessRuleViolationException>(() =>
            register.RegisterAssetOsAsync(new RegisterAssetOsCommand(disposed.AssetId, "Ubuntu", "24.04", null), default));
    }
}
