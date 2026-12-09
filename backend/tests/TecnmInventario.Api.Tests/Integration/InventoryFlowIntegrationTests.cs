using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Common.Audit;
using TecnmInventario.Api.Common.Domain;
using TecnmInventario.Api.Common.Errors;
using TecnmInventario.Api.Modules.InventorySessions;

namespace TecnmInventario.Api.Tests.Integration;

/// <summary>
/// Levantamiento físico completo sobre PostgreSQL real: abrir conteo, escanear
/// (encontrado, repetido, sobrante, código inexistente), marcar no encontrado,
/// cerrar (lo pendiente queda no encontrado) y conciliar con sus reglas.
/// </summary>
[Trait("Category", "Integration")]
public sealed class InventoryFlowIntegrationTests : PostgresTestBase
{
    public InventoryFlowIntegrationTests(PostgresContainerFixture fixture)
        : base(fixture)
    {
    }

    [DockerFact]
    public async Task Conteo_completo_crear_escanear_marcar_cerrar_y_ajustar()
    {
        await using var db = await CreateDatabaseAsync();
        using var h = await AssetFlowsHarness.CreatePostgresAsync(db);
        var user = new FakeCurrentUser();
        var audit = new AuditLogService(h.Context, user);

        var found = h.AddAsset(AssetStatusCodes.Disponible);
        var missing = h.AddAsset(AssetStatusCodes.Disponible);
        var pending = h.AddAsset(AssetStatusCodes.Disponible);
        var elsewhere = h.AddAsset(AssetStatusCodes.Disponible);
        elsewhere.CurrentLocationId = AssetFlowsHarness.LocationB;
        h.Context.SaveChanges();

        // Crear: un solo conteo abierto por ubicación.
        var create = new InventorySessionsService(h.Context, user, audit, TestRunners.NoValidators, TestRunners.Inline);
        var session = await create.CreateInventorySessionAsync(new CreateInventorySessionCommand("Conteo almacén", AssetFlowsHarness.LocationA), default);
        var sessionId = session.InventorySessionId;
        Assert.Equal(1, await db.CountAsync("inventory_records",
            $"inventory_session_id = {sessionId} and asset_id = {pending.AssetId} and checked_at is null"));
        Assert.Equal(0, await db.CountAsync("inventory_records",
            $"inventory_session_id = {sessionId} and asset_id = {elsewhere.AssetId}"));
        await Assert.ThrowsAsync<BusinessRuleViolationException>(() =>
            create.CreateInventorySessionAsync(new CreateInventorySessionCommand("Otro", AssetFlowsHarness.LocationA), default));

        // Escanear: encontrado, repetido sin cambios, sobrante y código inexistente.
        var scan = new InventorySessionsService(h.Context, user, audit, TestRunners.NoValidators, TestRunners.Inline);
        var first = await scan.ScanInventoryAssetAsync(new ScanInventoryAssetCommand(sessionId, found.InventoryCode.ToLower(), null, null), default);
        Assert.Equal(InventoryRecordStatusCodes.Encontrado, first.Status);
        Assert.False(first.AlreadyChecked);
        Assert.True((await scan.ScanInventoryAssetAsync(new ScanInventoryAssetCommand(sessionId, found.InventoryCode, null, null), default)).AlreadyChecked);
        Assert.Equal(InventoryRecordStatusCodes.Sobrante,
            (await scan.ScanInventoryAssetAsync(new ScanInventoryAssetCommand(sessionId, elsewhere.InventoryCode, null, null), default)).Status);
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            scan.ScanInventoryAssetAsync(new ScanInventoryAssetCommand(sessionId, "NO-EXISTE-999", null, null), default));

        // Marcar no encontrado: versión vieja → 409 (contexto aparte para no ensuciar el tracker).
        var missingRecord = await h.Context.InventoryRecords.AsNoTracking()
            .SingleAsync(r => r.InventorySessionId == sessionId && r.AssetId == missing.AssetId);
        await using (var other = db.CreateContext())
        {
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() =>
                new InventorySessionsService(other, user, new AuditLogService(other, user), TestRunners.NoValidators, TestRunners.Inline)
                    .MarkInventoryRecordNotFoundAsync(new MarkInventoryRecordNotFoundCommand(sessionId, missingRecord.InventoryRecordId, missingRecord.Version + 5), default)
                    );
        }
        var marked = await new InventorySessionsService(h.Context, user, audit, TestRunners.NoValidators, TestRunners.Inline)
            .MarkInventoryRecordNotFoundAsync(new MarkInventoryRecordNotFoundCommand(sessionId, missingRecord.InventoryRecordId, missingRecord.Version), default);
        Assert.Equal(InventoryRecordStatusCodes.NoEncontrado, marked.Status);

        // Ajustar exige el conteo cerrado.
        var adjust = new InventorySessionsService(h.Context, user, audit, TestRunners.NoValidators, TestRunners.Inline);
        await Assert.ThrowsAsync<BusinessRuleViolationException>(() =>
            adjust.AdjustInventoryRecordAsync(new AdjustInventoryRecordCommand(sessionId, marked.InventoryRecordId, marked.Version, InventoryAdjustmentCodes.SinCambio, null), default));

        // Cerrar: lo que nadie revisó queda no encontrado; después no se escanea.
        var closed = await new InventorySessionsService(h.Context, user, audit, TestRunners.NoValidators, TestRunners.Inline)
            .CloseInventorySessionAsync(new CloseInventorySessionCommand(sessionId, session.Version), default);
        Assert.Equal(InventorySessionStatusCodes.Cerrada, closed.Status);
        Assert.Equal(1, await db.CountAsync("inventory_records",
            $"inventory_session_id = {sessionId} and asset_id = {pending.AssetId} and checked_at is not null and found = false"));
        await Assert.ThrowsAsync<BusinessRuleViolationException>(() =>
            scan.ScanInventoryAssetAsync(new ScanInventoryAssetCommand(sessionId, pending.InventoryCode, null, null), default));

        // Conciliar: encontrado en su lugar no requiere ajuste; no encontrado no se mueve; dos veces no.
        await Assert.ThrowsAsync<BusinessRuleViolationException>(() =>
            adjust.AdjustInventoryRecordAsync(new AdjustInventoryRecordCommand(sessionId, first.InventoryRecordId, 1, InventoryAdjustmentCodes.SinCambio, null), default));
        var pendingRecord = await h.Context.InventoryRecords.AsNoTracking()
            .SingleAsync(r => r.InventorySessionId == sessionId && r.AssetId == pending.AssetId);
        await Assert.ThrowsAsync<BusinessRuleViolationException>(() =>
            adjust.AdjustInventoryRecordAsync(new AdjustInventoryRecordCommand(sessionId, pendingRecord.InventoryRecordId, pendingRecord.Version, InventoryAdjustmentCodes.Movimiento, null), default));

        var adjusted = await adjust.AdjustInventoryRecordAsync(new AdjustInventoryRecordCommand(sessionId, marked.InventoryRecordId, marked.Version, InventoryAdjustmentCodes.SinCambio, null), default);
        Assert.Equal(InventoryAdjustmentCodes.SinCambio, adjusted.Adjustment);
        await Assert.ThrowsAsync<BusinessRuleViolationException>(() =>
            adjust.AdjustInventoryRecordAsync(new AdjustInventoryRecordCommand(sessionId, marked.InventoryRecordId, adjusted.Version, InventoryAdjustmentCodes.SinCambio, null), default));

        // Auditoría: alta y cierre del conteo, y cada cambio de renglón.
        Assert.Equal(1, await db.CountAsync("audit_log", $"table_name = 'inventory_sessions' and record_id = {sessionId} and action = 'INSERT'"));
        Assert.Equal(1, await db.CountAsync("audit_log", $"table_name = 'inventory_sessions' and record_id = {sessionId} and action = 'UPDATE'"));
        Assert.True(await db.CountAsync("audit_log", $"table_name = 'inventory_records'") >= 4);
    }
}
