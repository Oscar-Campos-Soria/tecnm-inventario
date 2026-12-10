using System.Globalization;
using System.Net;

namespace TecnmInventario.Api.Tests.Integration;

// ═══════════════════════════════════════════════════════════════════════════
// Registro retroactivo (POST /api/maintenance/record): un mantenimiento YA
// realizado nace COMPLETADO, sin tocar el estado del activo ni el incidente.
// HTTP (API real + PostgreSQL). Datos ficticios.
// ═══════════════════════════════════════════════════════════════════════════

[Trait("Category", "Integration")]
public sealed class MaintenanceRecordTests : MaintenanceTestBase
{
    public MaintenanceRecordTests(PostgresContainerFixture fixture)
        : base(fixture) { }

    private static string Iso(DateTime value) => value.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);

    private static string DaysAgo(int days) => Iso(DateTime.UtcNow.AddDays(-days));

    private static Task<HttpResponseMessage> RecordAsync(MaintenanceEnv env, object body, string? token = null)
        => env.PostAsync("/api/maintenance/record", body, token);

    [DockerFact]
    public async Task SinFechaDeRealizacion_400_NoError500()
    {
        await using var env = await CreateEnvAsync();
        var response = await RecordAsync(env, new { assetId = await env.InsertAssetAsync(), maintenanceTypeId = env.TypeId, description = "Sin fecha" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("La fecha de realización es obligatoria.", await response.Content.ReadAsStringAsync());
    }

    private static object Body(
        MaintenanceEnv env,
        long assetId,
        string? performedAt = null,
        string? startedAt = null,
        string? description = "Limpieza interna y cambio de pasta térmica",
        decimal? cost = null,
        string? nextMaintenanceAt = null,
        long? incidentId = null,
        long? typeId = null,
        long? performedBy = null)
        => new
        {
            assetId,
            maintenanceTypeId = typeId ?? env.TypeId,
            performedAt = performedAt ?? DaysAgo(3),
            startedAt,
            description,
            partsUsed = "Pasta térmica",
            cost,
            nextMaintenanceAt,
            performedBy,
            incidentId,
        };

    // detail + mensajes de errors, ya decodificados (el JSON puede escapar acentos).
    private static async Task AssertBadRequestAsync(HttpResponseMessage response, string message)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await MaintenanceEnv.ReadAsync(response);
        var texts = new List<string>();
        if (body.TryGetProperty("detail", out var detail) && detail.ValueKind == System.Text.Json.JsonValueKind.String)
            texts.Add(detail.GetString()!);
        if (body.TryGetProperty("errors", out var errors) && errors.ValueKind == System.Text.Json.JsonValueKind.Object)
            foreach (var field in errors.EnumerateObject())
                texts.AddRange(field.Value.EnumerateArray().Select(e => e.GetString()!));
        Assert.Contains(texts, t => t.Contains(message, StringComparison.Ordinal));
    }

    // ── Éxito ──────────────────────────────────────────────────────────────

    [DockerFact]
    public async Task Registrar_201_Completado_ConFechas_YActivoSinCambios()
    {
        await using var env = await CreateEnvAsync();
        var assetId = await env.InsertAssetAsync("ASIGNADO");
        var assetVersion = await env.AssetVersionAsync(assetId);
        var performedAt = DaysAgo(5);

        var response = await RecordAsync(env, Body(env, assetId, performedAt: performedAt, cost: 850.50m));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await MaintenanceEnv.ReadAsync(response);
        var id = body.GetProperty("maintenanceRecordId").GetInt64();
        Assert.Equal("COMPLETADO", body.GetProperty("status").GetString());
        Assert.Equal(assetId, body.GetProperty("assetId").GetInt64());
        Assert.True(body.GetProperty("version").GetInt32() >= 1);
        Assert.EndsWith($"/api/maintenance/{id}", response.Headers.Location!.ToString());

        // Fechas: performed_at = la enviada; started_at por omisión = performed_at.
        Assert.Equal(performedAt.Replace("Z", ".000000Z"), await env.IsoAsync(id, "performed_at"));
        Assert.True(await env.Db.ScalarAsync<bool>(
            $"SELECT started_at = performed_at FROM inventario.maintenance_records WHERE maintenance_record_id = {id}"));
        // Técnico por omisión: quien registra. Sin estado del activo antes/después (dato desconocido).
        Assert.Equal(env.AdminId, await env.Db.ScalarAsync<long>(
            $"SELECT performed_by FROM inventario.maintenance_records WHERE maintenance_record_id = {id}"));
        Assert.Null(await env.RecordStatusColumnAsync(id, "status_before_id"));
        Assert.Null(await env.RecordStatusColumnAsync(id, "status_after_id"));

        // El activo NO cambia (ni estado, ni versión, ni auditoría del activo).
        Assert.Equal("ASIGNADO", await env.AssetStatusAsync(assetId));
        Assert.Equal(assetVersion, await env.AssetVersionAsync(assetId));
        Assert.Equal(0, await env.Db.ScalarAsync<long>(
            $"SELECT count(*) FROM inventario.audit_log WHERE table_name = 'assets' AND record_id = {assetId}"));
    }

    [DockerFact]
    public async Task Registrar_ConInicioExplicito_LoGuarda()
    {
        await using var env = await CreateEnvAsync();
        var assetId = await env.InsertAssetAsync();
        var startedAt = DaysAgo(6);

        var response = await RecordAsync(env, Body(env, assetId, performedAt: DaysAgo(5), startedAt: startedAt));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = (await MaintenanceEnv.ReadAsync(response)).GetProperty("maintenanceRecordId").GetInt64();
        Assert.Equal(startedAt.Replace("Z", ".000000Z"), await env.IsoAsync(id, "started_at"));
    }

    [DockerFact]
    public async Task Registrar_AuditaINSERT_ConProyeccionExplicita()
    {
        await using var env = await CreateEnvAsync();
        var assetId = await env.InsertAssetAsync();

        var response = await RecordAsync(env, Body(env, assetId, cost: 120m));
        var id = (await MaintenanceEnv.ReadAsync(response)).GetProperty("maintenanceRecordId").GetInt64();

        Assert.Equal(1, await env.AuditCountAsync("maintenance_records", id, "INSERT"));
        Assert.Equal(0, await env.AuditCountAsync("maintenance_records", id, "UPDATE"));
        Assert.Equal("COMPLETADO", await env.ScalarOrNullAsync($"""
            SELECT new_data->>'Status' FROM inventario.audit_log
            WHERE table_name = 'maintenance_records' AND record_id = {id} AND action = 'INSERT'
            """));
        Assert.Equal("true", await env.ScalarOrNullAsync($"""
            SELECT (new_data->>'Retroactive')::text FROM inventario.audit_log
            WHERE table_name = 'maintenance_records' AND record_id = {id} AND action = 'INSERT'
            """));
    }

    [DockerFact]
    public async Task Registrar_ConIncidente_LoVinculaSinResolverlo()
    {
        await using var env = await CreateEnvAsync();
        var assetId = await env.InsertAssetAsync("CON_FALLA");
        var incidentId = await env.InsertIncidentAsync(assetId, "ABIERTO");

        var response = await RecordAsync(env, Body(env, assetId, incidentId: incidentId, typeId: await env.TypeIdAsync("CORRECTIVO")));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = (await MaintenanceEnv.ReadAsync(response)).GetProperty("maintenanceRecordId").GetInt64();
        Assert.Equal(incidentId, await env.Db.ScalarAsync<long>(
            $"SELECT incident_id FROM inventario.maintenance_records WHERE maintenance_record_id = {id}"));
        Assert.Equal("ABIERTO", await env.ScalarOrNullAsync($"""
            SELECT s.code FROM inventario.incidents i JOIN inventario.incident_statuses s ON s.incident_status_id = i.incident_status_id
            WHERE i.incident_id = {incidentId}
            """));
        Assert.Equal("CON_FALLA", await env.AssetStatusAsync(assetId));
    }

    [DockerFact]
    public async Task Registrar_ConIncidenteResuelto_SePermite()
    {
        await using var env = await CreateEnvAsync();
        var assetId = await env.InsertAssetAsync();
        var incidentId = await env.InsertIncidentAsync(assetId, "RESUELTO");

        var response = await RecordAsync(env, Body(env, assetId, incidentId: incidentId));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [DockerFact]
    public async Task Registrar_ConUnEnCurso_SePermite_YElActivoSigueEnMantenimiento()
    {
        await using var env = await CreateEnvAsync();
        var assetId = await env.InsertAssetAsync("EN_MANTENIMIENTO");
        var inProgress = await env.InsertRecordAsync(assetId, "EN_CURSO", startedAt: DaysAgo(1));

        var response = await RecordAsync(env, Body(env, assetId, performedAt: DaysAgo(20)));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("EN_MANTENIMIENTO", await env.AssetStatusAsync(assetId));
        Assert.Equal("EN_CURSO", await env.RecordStatusAsync(inProgress));
        Assert.Equal(1, await env.Db.ScalarAsync<long>(
            $"SELECT count(*) FROM inventario.maintenance_records WHERE asset_id = {assetId} AND status = 'EN_CURSO' AND NOT is_deleted"));
    }

    // ── Aparece en las consultas existentes ────────────────────────────────

    [DockerFact]
    public async Task Registrado_ApareceEnListadoYDetalle()
    {
        await using var env = await CreateEnvAsync();
        var assetId = await env.InsertAssetAsync();
        var response = await RecordAsync(env, Body(env, assetId, cost: 99.90m));
        var id = (await MaintenanceEnv.ReadAsync(response)).GetProperty("maintenanceRecordId").GetInt64();

        var list = await env.GetAsync($"/api/maintenance?assetId={assetId}");
        Assert.Equal(HttpStatusCode.OK, list.Status);
        Assert.Contains(id, MaintenanceEnv.Ids(list.Body.GetProperty("items")));

        var detail = await env.GetAsync($"/api/maintenance/{id}");
        Assert.Equal(HttpStatusCode.OK, detail.Status);
        Assert.Equal("COMPLETADO", detail.Body.GetProperty("status").GetString());
        Assert.Equal("Limpieza interna y cambio de pasta térmica", detail.Body.GetProperty("description").GetString());
        Assert.Equal(99.90m, detail.Body.GetProperty("cost").GetDecimal());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, detail.Body.GetProperty("statusBefore").ValueKind);
    }

    [DockerFact]
    public async Task PreventivoConProximoEnLaVentana_ApareceEnDueWithoutSchedule()
    {
        await using var env = await CreateEnvAsync();
        var assetId = await env.InsertAssetAsync();
        var response = await RecordAsync(env, Body(env, assetId, performedAt: DaysAgo(170), nextMaintenanceAt: Iso(DateTime.UtcNow.AddDays(10))));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = (await MaintenanceEnv.ReadAsync(response)).GetProperty("maintenanceRecordId").GetInt64();

        var schedule = await env.GetAsync("/api/maintenance/schedule?days=30");

        Assert.Equal(HttpStatusCode.OK, schedule.Status);
        Assert.Contains(id, MaintenanceEnv.Ids(schedule.Body.GetProperty("dueWithoutSchedule")));
    }

    // ── Validación (400) ───────────────────────────────────────────────────

    [DockerFact]
    public async Task FechaFutura_400()
    {
        await using var env = await CreateEnvAsync();
        var assetId = await env.InsertAssetAsync();
        await AssertBadRequestAsync(
            await RecordAsync(env, Body(env, assetId, performedAt: Iso(DateTime.UtcNow.AddDays(1)))),
            "La fecha de realización no puede ser futura.");
    }

    [DockerFact]
    public async Task InicioPosteriorALaRealizacion_400()
    {
        await using var env = await CreateEnvAsync();
        var assetId = await env.InsertAssetAsync();
        await AssertBadRequestAsync(
            await RecordAsync(env, Body(env, assetId, performedAt: DaysAgo(5), startedAt: DaysAgo(4))),
            "El inicio no puede ser posterior a la fecha de realización.");
    }

    [DockerTheory]
    [InlineData(0)]
    [InlineData(-3)]
    public async Task ProximoNoPosteriorALaRealizacion_400(int offsetDays)
    {
        await using var env = await CreateEnvAsync();
        var assetId = await env.InsertAssetAsync();
        var performed = DateTime.UtcNow.AddDays(-5);
        await AssertBadRequestAsync(
            await RecordAsync(env, Body(env, assetId, performedAt: Iso(performed), nextMaintenanceAt: Iso(performed.AddDays(offsetDays)))),
            "La fecha del próximo mantenimiento debe ser posterior a la de realización.");
    }

    [DockerTheory]
    [InlineData("10.123", "El costo admite como máximo 2 decimales.")]
    [InlineData("-1", "El costo no puede ser negativo.")]
    public async Task CostoInvalido_400(string cost, string message)
    {
        await using var env = await CreateEnvAsync();
        var assetId = await env.InsertAssetAsync();
        await AssertBadRequestAsync(
            await RecordAsync(env, Body(env, assetId, cost: decimal.Parse(cost, CultureInfo.InvariantCulture))),
            message);
    }

    [DockerTheory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task SinDescripcion_400(string? description)
    {
        await using var env = await CreateEnvAsync();
        var assetId = await env.InsertAssetAsync();
        await AssertBadRequestAsync(
            await RecordAsync(env, Body(env, assetId, description: description)),
            "Describe qué se hizo en el mantenimiento.");
    }

    [DockerFact]
    public async Task ActivoDadoDeBaja_400()
    {
        await using var env = await CreateEnvAsync();
        var assetId = await env.InsertAssetAsync("DADO_DE_BAJA");
        await AssertBadRequestAsync(
            await RecordAsync(env, Body(env, assetId)),
            "No se puede registrar un mantenimiento sobre un activo dado de baja.");
        Assert.Equal(0, await env.Db.ScalarAsync<long>($"SELECT count(*) FROM inventario.maintenance_records WHERE asset_id = {assetId}"));
    }

    [DockerFact]
    public async Task ActivoBorradoLogicamente_400()
    {
        await using var env = await CreateEnvAsync();
        var assetId = await env.InsertAssetAsync();
        await env.SetAssetAsync(assetId, "is_deleted = true, deleted_at = now()");
        await AssertBadRequestAsync(
            await RecordAsync(env, Body(env, assetId)),
            $"No se puede registrar el mantenimiento: el activo #{assetId} está eliminado lógicamente.");
    }

    [DockerFact]
    public async Task IncidenteDeOtroActivo_400()
    {
        await using var env = await CreateEnvAsync();
        var assetId = await env.InsertAssetAsync();
        var otherIncident = await env.InsertIncidentAsync(await env.InsertAssetAsync(), "ABIERTO");
        await AssertBadRequestAsync(
            await RecordAsync(env, Body(env, assetId, incidentId: otherIncident)),
            "El incidente indicado no pertenece a este activo.");
    }

    // ── Permisos ───────────────────────────────────────────────────────────

    [DockerFact]
    public async Task SinMaintenanceManage_403()
    {
        await using var env = await CreateEnvAsync();
        var assetId = await env.InsertAssetAsync();
        var (token, _) = await env.CreateUserAsync("rec_responsable", "USUARIO_GENERAL");

        var response = await RecordAsync(env, Body(env, assetId), token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(0, await env.Db.ScalarAsync<long>($"SELECT count(*) FROM inventario.maintenance_records WHERE asset_id = {assetId}"));
    }
}
