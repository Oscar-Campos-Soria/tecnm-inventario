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
        var moved = h.AddAsset(AssetStatusCodes.Disponible);
        var disposed = h.AddAsset(AssetStatusCodes.DadoDeBaja);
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
        Assert.Equal(InventoryRecordStatusCodes.EnOtroLugar,
            (await scan.ScanInventoryAssetAsync(new ScanInventoryAssetCommand(sessionId, moved.InventoryCode, AssetFlowsHarness.LocationB, null), default)).Status);
        Assert.Equal(0, await db.CountAsync("inventory_records", $"inventory_session_id = {sessionId} and asset_id = {disposed.AssetId}"));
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

        // "Sí está" corrige un "No está": escanearlo en su ubicación esperada lo deja encontrado.
        var corrected = await scan.ScanInventoryAssetAsync(
            new ScanInventoryAssetCommand(sessionId, missing.InventoryCode, missingRecord.ExpectedLocationId, null), default);
        Assert.Equal(InventoryRecordStatusCodes.Encontrado, corrected.Status);
        Assert.False(corrected.AlreadyChecked);
        var correctedRecord = await h.Context.InventoryRecords.AsNoTracking().SingleAsync(r => r.InventoryRecordId == corrected.InventoryRecordId);
        marked = await new InventorySessionsService(h.Context, user, audit, TestRunners.NoValidators, TestRunners.Inline)
            .MarkInventoryRecordNotFoundAsync(new MarkInventoryRecordNotFoundCommand(sessionId, correctedRecord.InventoryRecordId, correctedRecord.Version), default);

        // Detalle paginado: resumen del conteo completo, orden por resultado y filtro.
        Task<InventorySessionDetail> Detail(int page, int size, string? status = null) =>
            scan.GetInventorySessionByIdAsync(new GetInventorySessionByIdQuery(sessionId, page, size, status), default);
        var all = await Detail(1, 100);
        Assert.Equal(session.ExpectedAssets + 1, all.Records.TotalCount); // + el sobrante
        Assert.Equal(all.Records.TotalCount, all.Summary.Values.Sum());
        Assert.Equal(all.Records.Items.GroupBy(r => r.Status).ToDictionary(g => g.Key, g => g.Count()), all.Summary);
        Assert.Equal(3, all.ToReconcile); // sobrante, en otro lugar y no encontrado
        var order = InventoryRecordStatusCodes.DisplayOrder.ToList();
        Assert.Equal(all.Records.Items.Select(r => order.IndexOf(r.Status)).Order(), all.Records.Items.Select(r => order.IndexOf(r.Status)));
        var second = await Detail(2, 1);
        Assert.Equal(all.Records.Items[1].InventoryRecordId, Assert.Single(second.Records.Items).InventoryRecordId);
        Assert.Equal(all.Summary, second.Summary);
        foreach (var status in order)
        {
            var filtered = await Detail(1, 100, status);
            Assert.All(filtered.Records.Items, r => Assert.Equal(status, r.Status));
            Assert.Equal(all.Summary.GetValueOrDefault(status), filtered.Records.TotalCount);
            Assert.Equal(filtered.Records.TotalCount, filtered.Records.Items.Count);
        }
        Assert.False(new GetInventorySessionByIdValidator().Validate(new GetInventorySessionByIdQuery(sessionId, Status: "OTRO")).IsValid);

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
