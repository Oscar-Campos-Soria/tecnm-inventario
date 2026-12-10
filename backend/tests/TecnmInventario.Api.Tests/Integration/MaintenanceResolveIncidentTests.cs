using System.Net;
using Microsoft.Extensions.DependencyInjection;
using TecnmInventario.Api.Common.Audit;

namespace TecnmInventario.Api.Tests.Integration;

// ═══════════════════════════════════════════════════════════════════════════
// Completar un correctivo resolviendo su incidente en un paso
// (POST /api/maintenance/{id}/complete con resolveIncident). HTTP + PostgreSQL.
// ═══════════════════════════════════════════════════════════════════════════

[Trait("Category", "Integration")]
public sealed class MaintenanceResolveIncidentTests : MaintenanceTestBase
{
    private const int RaceIterations = 5;

    public MaintenanceResolveIncidentTests(PostgresContainerFixture fixture)
        : base(fixture) { }

    private static async Task<(long AssetId, long IncidentId, long RecordId)> CorrectiveInProgressAsync(
        MaintenanceEnv env, string typeCode = "CORRECTIVO", string incidentStatus = "EN_REPARACION")
    {
        var assetId = await env.InsertAssetAsync("EN_MANTENIMIENTO");
        var incidentId = await env.InsertIncidentAsync(assetId, incidentStatus);
        var recordId = await env.InsertRecordAsync(
            assetId, "EN_CURSO", startedAt: "2026-11-30T09:00:00Z", typeCode: typeCode,
            incidentId: incidentId, statusBefore: "CON_FALLA");
        return (assetId, incidentId, recordId);
    }

    private static async Task<HttpResponseMessage> CompleteResolvingAsync(MaintenanceEnv env, long recordId, string? token = null)
        => await env.CompleteAsync(recordId, 0, new
        {
            expectedVersion = await env.RecordVersionAsync(recordId),
            resolveIncident = true,
            incidentSolution = "Se cambió la fuente de poder"
        }, token);

    private static Task<string> IncidentStatusAsync(MaintenanceEnv env, long incidentId)
        => env.Db.ScalarAsync<string>($"""
            SELECT s.code FROM inventario.incidents i
            JOIN inventario.incident_statuses s ON s.incident_status_id = i.incident_status_id
            WHERE i.incident_id = {incidentId}
            """);

    [DockerFact]
    public async Task Correctivo_ResuelveSuIncidente_YLiberaElActivo()
    {
        await using var env = await CreateEnvAsync();
        var (assetId, incidentId, recordId) = await CorrectiveInProgressAsync(env);

        var response = await CompleteResolvingAsync(env, recordId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await MaintenanceEnv.ReadAsync(response);
        Assert.Equal(incidentId, body.GetProperty("resolvedIncidentId").GetInt64());
        Assert.Equal("COMPLETADO", await env.RecordStatusAsync(recordId));
        Assert.Equal("RESUELTO", await IncidentStatusAsync(env, incidentId));
        Assert.Equal("Se cambió la fuente de poder", await env.Db.ScalarAsync<string>(
            $"SELECT solution FROM inventario.incidents WHERE incident_id = {incidentId}"));
        Assert.Equal("DISPONIBLE", await env.AssetStatusAsync(assetId));
        Assert.Equal(1, await env.AuditCountAsync("incidents", incidentId, "UPDATE"));
        Assert.Equal(1, await env.AuditCountAsync("maintenance_records", recordId, "UPDATE"));
    }

    [DockerFact]
    public async Task TecnicoConAmbosPermisos_ResuelveElIncidente()
    {
        await using var env = await CreateEnvAsync();
        var (_, incidentId, recordId) = await CorrectiveInProgressAsync(env);
        var (token, _) = await env.CreateUserAsync("c1_tecnico", "TECNICO");

        var response = await CompleteResolvingAsync(env, recordId, token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("RESUELTO", await IncidentStatusAsync(env, incidentId));
    }

    // Ningún rol fijo tiene maintenance.manage sin incidents.resolve; la comprobación del servicio
    // (MaintenanceService.CompleteMaintenanceAsync) se protege con un rol de prueba que solo gestiona mantenimiento.
    private static async Task<string> MaintenanceOnlyUserAsync(MaintenanceEnv env, string username)
    {
        await env.Db.ExecuteAsync("""
            INSERT INTO inventario.roles (code, name) VALUES ('ZZ_SOLO_MANT', 'Solo mantenimiento (prueba)')
            ON CONFLICT (code) DO NOTHING;
            INSERT INTO inventario.role_permissions (role_id, permission_id)
            SELECT r.role_id, p.permission_id FROM inventario.roles r, inventario.permissions p
            WHERE r.code = 'ZZ_SOLO_MANT' AND p.code IN ('maintenance.view', 'maintenance.manage')
            ON CONFLICT DO NOTHING;
            """);
        return (await env.CreateUserAsync(username, "ZZ_SOLO_MANT")).Token;
    }

    [DockerFact]
    public async Task ManageSinIncidentsResolve_403_YNoCambiaNada()
    {
        await using var env = await CreateEnvAsync();
        var (assetId, incidentId, recordId) = await CorrectiveInProgressAsync(env);
        var recordVersion = await env.RecordVersionAsync(recordId);
        var token = await MaintenanceOnlyUserAsync(env, "c1_solo_mant");

        var response = await CompleteResolvingAsync(env, recordId, token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var body = await MaintenanceEnv.ReadAsync(response);
        Assert.Equal("No tienes permiso para realizar esta acción.", body.GetProperty("detail").GetString());
        Assert.Equal("EN_CURSO", await env.RecordStatusAsync(recordId));
        Assert.Equal(recordVersion, await env.RecordVersionAsync(recordId));
        Assert.Equal("EN_REPARACION", await IncidentStatusAsync(env, incidentId));
        Assert.Equal("EN_MANTENIMIENTO", await env.AssetStatusAsync(assetId));
        Assert.Equal(0, await env.AuditCountAsync("incidents", incidentId, "UPDATE"));
        Assert.Equal(0, await env.AuditCountAsync("maintenance_records", recordId, "UPDATE"));
    }

    [DockerFact]
    public async Task ManageSinIncidentsResolve_SinResolverIncidente_CompletaNormal()
    {
        // Sin resolveIncident no hace falta incidents.resolve: completar sigue igual.
        await using var env = await CreateEnvAsync();
        var (_, incidentId, recordId) = await CorrectiveInProgressAsync(env);
        var token = await MaintenanceOnlyUserAsync(env, "c1_solo_mant_b");

        var response = await env.CompleteAsync(recordId, 0, new { expectedVersion = await env.RecordVersionAsync(recordId) }, token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("EN_REPARACION", await IncidentStatusAsync(env, incidentId));
    }

    [DockerTheory]
    [InlineData("PREVENTIVO", "EN_REPARACION")]
    [InlineData("CORRECTIVO", "RESUELTO")]
    public async Task SinCorrectivoOIncidenteAbierto_400_YNoCambiaNada(string typeCode, string incidentStatus)
    {
        await using var env = await CreateEnvAsync();
        var (assetId, incidentId, recordId) = await CorrectiveInProgressAsync(env, typeCode, incidentStatus);

        var response = await CompleteResolvingAsync(env, recordId);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("EN_CURSO", await env.RecordStatusAsync(recordId));
        Assert.Equal(incidentStatus, await IncidentStatusAsync(env, incidentId));
        Assert.Equal("EN_MANTENIMIENTO", await env.AssetStatusAsync(assetId));
        Assert.Equal(0, await env.AuditCountAsync("incidents", incidentId, "UPDATE"));
    }

    [DockerFact]
    public async Task SinSolucion_400DeValidacion()
    {
        await using var env = await CreateEnvAsync();
        var (_, incidentId, recordId) = await CorrectiveInProgressAsync(env);

        var response = await env.CompleteAsync(recordId, 0, new
        {
            expectedVersion = await env.RecordVersionAsync(recordId),
            resolveIncident = true,
            incidentSolution = "  "
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("EN_REPARACION", await IncidentStatusAsync(env, incidentId));
    }

    [DockerFact]
    public async Task FalloDespuesDeResolver_NoQuedaNada()
    {
        // La auditoría del mantenimiento (último paso) falla: el incidente ya resuelto debe revertirse.
        await using var env = await CreateEnvAsync(services => services.AddScoped<IAuditLogService>(
            sp => new FailOnTableAudit(ActivatorUtilities.CreateInstance<AuditLogService>(sp), "maintenance_records")));
        var (assetId, incidentId, recordId) = await CorrectiveInProgressAsync(env);

        var response = await CompleteResolvingAsync(env, recordId);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("EN_CURSO", await env.RecordStatusAsync(recordId));
        Assert.Equal("EN_REPARACION", await IncidentStatusAsync(env, incidentId));
        Assert.Equal("EN_MANTENIMIENTO", await env.AssetStatusAsync(assetId));
        Assert.Equal(0, await env.AuditCountAsync("incidents", incidentId, "UPDATE"));
    }

    [DockerFact]
    public async Task CarreraConResolveIncident_ElIncidenteSeResuelveUnaSolaVez_NuncaUn500()
    {
        await using var env = await CreateEnvAsync();
        var failures = new List<string>();

        for (var iteration = 1; iteration <= RaceIterations; iteration++)
        {
            var (_, incidentId, recordId) = await CorrectiveInProgressAsync(env);
            var gate = new TaskCompletionSource();

            var complete = Task.Run(async () => { await gate.Task; return (await CompleteResolvingAsync(env, recordId)).StatusCode; });
            var resolve = Task.Run(async () => { await gate.Task; return (await env.ResolveIncidentAsync(incidentId)).StatusCode; });
            gate.SetResult();
            var codes = await Task.WhenAll(complete, resolve);

            var resolutions = await env.Db.CountAsync("audit_log",
                $"table_name = 'incidents' AND record_id = {incidentId} AND new_data ->> 'Status' = 'RESUELTO'");
            var ok = codes.Count(c => c == HttpStatusCode.OK);
            var rejected = codes.Count(c => c is HttpStatusCode.BadRequest or HttpStatusCode.Conflict);
            if (ok != 1 || rejected != 1 || resolutions != 1 || await IncidentStatusAsync(env, incidentId) != "RESUELTO")
            {
                failures.Add($"iteración {iteration}: códigos [{string.Join(", ", codes)}], resoluciones={resolutions}");
            }
        }

        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    private sealed class FailOnTableAudit(IAuditLogService inner, string table) : IAuditLogService
    {
        public Task LogAsync(string tableName, long recordId, string action, object? oldData, object? newData,
            CancellationToken cancellationToken)
            => tableName == table
                ? throw new InvalidOperationException("Fallo simulado de auditoría.")
                : inner.LogAsync(tableName, recordId, action, oldData, newData, cancellationToken);
    }
}
