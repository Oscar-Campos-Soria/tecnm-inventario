using Npgsql;

namespace TecnmInventario.Api.Tests.Integration;

// ═══════════════════════════════════════════════════════════════════════════
// Compatibilidad de scripts/add-maintenance-workflow.sql con una BD donde ya
// corrió el mantenimiento anterior (scripts/add-maintenance-fields.sql):
// incident_id con FK sin nombre, cost numeric(12,2) con CHECK sin nombre e
// índices ix_maintenance_records_asset / ix_maintenance_records_next.
//
// BD "limpia" = clon de la plantilla sin las columnas del flujo M.1 ni las de
// add-maintenance-fields.sql (con ellas se van sus FK, CHECK e índices).
// Luego: add-maintenance-fields.sql -> filas como las creaba ese código ->
// add-maintenance-workflow.sql dos veces -> verificación. Datos ficticios.
// ═══════════════════════════════════════════════════════════════════════════

[Trait("Category", "Integration")]
public sealed class MaintenanceLegacySchemaTests : PostgresTestBase
{
    public MaintenanceLegacySchemaTests(PostgresContainerFixture fixture)
        : base(fixture) { }

    [DockerFact]
    public async Task Workflow_SobreBdConAddMaintenanceFields_ReutilizaFkYCheck_AmpliaCost_YRellenaEstados()
    {
        await using var db = await CreateDatabaseAsync();

        // 1. BD limpia: sin columnas del flujo ni de add-maintenance-fields.sql.
        await db.ExecuteAsync("""
            DROP INDEX IF EXISTS inventario.ix_maintenance_records_next;
            DROP INDEX IF EXISTS inventario.ix_maintenance_records_asset;
            ALTER TABLE inventario.maintenance_records
              DROP COLUMN IF EXISTS status,
              DROP COLUMN IF EXISTS started_at,
              DROP COLUMN IF EXISTS incident_id,
              DROP COLUMN IF EXISTS cost,
              DROP COLUMN IF EXISTS status_before_id,
              DROP COLUMN IF EXISTS status_after_id,
              DROP COLUMN IF EXISTS cancelled_at,
              DROP COLUMN IF EXISTS cancellation_reason
            """);
        Assert.Equal(0, await ConstraintCountAsync(db, "conname LIKE 'ck\\_maintenance\\_records\\_%'"));

        // 2. Mantenimiento anterior.
        await db.ExecuteAsync(await ReadScriptAsync("add-maintenance-fields.sql"));
        Assert.Equal(1, await ForeignKeysOnAsync(db, "incident_id"));
        Assert.Equal("numeric(12,2)", await ColumnTypeAsync(db, "cost"));
        Assert.Equal(0, await ConstraintCountAsync(db, "conname = 'fk_maintenance_records_incident'"));

        // 3. Filas como las creaba ese código.
        var assetId = await MaintenanceSql.InsertAssetAsync(db, "LEGACY-MANT-01");
        var preventivo = await TypeIdAsync(db, "PREVENTIVO");
        var correctivo = await TypeIdAsync(db, "CORRECTIVO");
        var userId = await db.ScalarAsync<long>("""
            INSERT INTO inventario.app_users (username, email, password_hash, first_name, last_name, role_id)
            SELECT 'legacy_mant', 'legacy_mant@test.local', 'x', 'Prueba', 'Legado', role_id
            FROM inventario.roles WHERE code = 'ADMIN'
            RETURNING user_id
            """);
        var incidentId = await db.ScalarAsync<long>($"""
            INSERT INTO inventario.incidents
                (asset_id, incident_type_id, incident_priority_id, incident_status_id, reported_by, title)
            SELECT {assetId}, it.incident_type_id, ip.incident_priority_id, ist.incident_status_id, {userId}, 'Falla ficticia'
            FROM inventario.incident_types it, inventario.incident_priorities ip, inventario.incident_statuses ist
            WHERE it.code = 'HARDWARE' AND ip.code = 'ALTA' AND ist.code = 'RESUELTO'
            RETURNING incident_id
            """);

        // Bitácora (CreateMaintenance): realizado, sin scheduled_at, correctivo ligado a su incidente y con costo.
        var bitacora = await InsertAsync(db, $"""
            (asset_id, maintenance_type_id, performed_by, performed_at, description, incident_id, cost)
            VALUES ({assetId}, {correctivo}, {userId}, '2026-05-10 15:00:00+00', 'Cambio de fuente', {incidentId}, 850.50)
            """);
        // Programado pendiente (ScheduleMaintenance): solo scheduled_at.
        var programado = await InsertAsync(db, $"""
            (asset_id, maintenance_type_id, scheduled_at, description)
            VALUES ({assetId}, {preventivo}, '2026-12-01 09:00:00+00', 'Limpieza interna')
            """);
        // Programado ya completado (CompleteMaintenance): scheduled_at + performed_at + próxima fecha.
        var completado = await InsertAsync(db, $"""
            (asset_id, maintenance_type_id, scheduled_at, performed_at, next_maintenance_at, parts_used, cost)
            VALUES ({assetId}, {preventivo}, '2026-04-01 08:00:00+00', '2026-04-02 10:00:00+00',
                    '2026-10-02 10:00:00+00', 'Pasta térmica', 120)
            """);
        // Bitácora borrada lógicamente (DeleteMaintenance).
        var borrado = await InsertAsync(db, $"""
            (asset_id, maintenance_type_id, performed_at, description, is_deleted, deleted_at)
            VALUES ({assetId}, {correctivo}, '2026-03-01 12:00:00+00', 'Registro por error', true, '2026-03-02 00:00:00+00')
            """);

        // 4. Flujo M.1, dos veces (idempotencia).
        var workflow = await ReadScriptAsync("add-maintenance-workflow.sql");
        await db.ExecuteAsync(workflow);
        var versionsAfterFirst = await VersionsAsync(db);
        await db.ExecuteAsync(workflow);
        Assert.Equal(versionsAfterFirst, await VersionsAsync(db));

        // 5a. Columnas.
        Assert.Equal("numeric(14,2)", await ColumnTypeAsync(db, "cost"));
        Assert.Equal("character varying(20)", await ColumnTypeAsync(db, "status"));
        foreach (var column in new[] { "started_at", "status_before_id", "status_after_id", "cancelled_at", "cancellation_reason", "incident_id" })
        {
            Assert.NotNull(await ColumnTypeAsync(db, column));
        }

        // 5b. Una sola FK sobre incident_id, con el nombre del flujo.
        Assert.Equal(1, await ForeignKeysOnAsync(db, "incident_id"));
        Assert.Equal(1, await ConstraintCountAsync(db, "conname = 'fk_maintenance_records_incident' AND contype = 'f'"));

        // 5c. CHECK: los 7 del flujo y ninguno extra sobre cost.
        Assert.Equal(7, await ConstraintCountAsync(db, "conname LIKE 'ck\\_maintenance\\_records\\_%' AND contype = 'c'"));
        Assert.Equal(1, await ChecksOnAsync(db, "cost"));
        await AssertRejectsAsync(db, $"UPDATE inventario.maintenance_records SET cost = -1 WHERE maintenance_record_id = {bitacora}",
            "ck_maintenance_records_cost");

        // 5d. Índices.
        foreach (var index in new[] { "ux_maintenance_one_in_progress", "ix_maintenance_status_scheduled", "ix_maintenance_records_next", "ix_maintenance_records_asset" })
        {
            Assert.Equal(1, await db.ScalarAsync<long>($"""
                SELECT count(*) FROM pg_indexes
                WHERE schemaname = 'inventario' AND tablename = 'maintenance_records' AND indexname = '{index}'
                """));
        }

        // 5e. Estado de las filas: cumplen los CHECK y conservan sus datos.
        Assert.Equal(("COMPLETADO", true, $"{incidentId}", "850.50"), await RowAsync(db, bitacora));
        Assert.Equal(("PROGRAMADO", false, "", ""), await RowAsync(db, programado));
        Assert.Equal(("COMPLETADO", true, "", "120.00"), await RowAsync(db, completado));
        Assert.Equal(("COMPLETADO", true, "", ""), await RowAsync(db, borrado));
        Assert.Equal(0, await db.ScalarAsync<long>($"""
            SELECT count(*) FROM inventario.maintenance_records
            WHERE asset_id = {assetId} AND (status = 'PROGRAMADO') <> (performed_at IS NULL)
            """));
    }

    private static async Task<string> ReadScriptAsync(string name)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Sql", name);
        Assert.True(File.Exists(path), $"No existe el script enlazado en el proyecto de tests: {path}");
        return await File.ReadAllTextAsync(path);
    }

    private static Task<long> TypeIdAsync(PostgresDatabase db, string code)
        => db.ScalarAsync<long>($"SELECT maintenance_type_id FROM inventario.maintenance_types WHERE code = '{code}'");

    private static Task<long> InsertAsync(PostgresDatabase db, string columnsAndValues)
        => db.ScalarAsync<long>($"INSERT INTO inventario.maintenance_records {columnsAndValues} RETURNING maintenance_record_id");

    private static Task<long> ConstraintCountAsync(PostgresDatabase db, string where)
        => db.ScalarAsync<long>($"""
            SELECT count(*) FROM pg_constraint
            WHERE conrelid = 'inventario.maintenance_records'::regclass AND {where}
            """);

    private static Task<long> ForeignKeysOnAsync(PostgresDatabase db, string column)
        => ConstraintsOnAsync(db, column, 'f');

    private static Task<long> ChecksOnAsync(PostgresDatabase db, string column)
        => ConstraintsOnAsync(db, column, 'c');

    private static Task<long> ConstraintsOnAsync(PostgresDatabase db, string column, char type)
        => db.ScalarAsync<long>($"""
            SELECT count(*) FROM pg_constraint con
            JOIN pg_attribute att ON att.attrelid = con.conrelid AND att.attname = '{column}' AND NOT att.attisdropped
            WHERE con.conrelid = 'inventario.maintenance_records'::regclass
              AND con.contype = '{type}' AND con.conkey = ARRAY[att.attnum]
            """);

    private static async Task<string?> ColumnTypeAsync(PostgresDatabase db, string column)
    {
        await using var connection = await db.OpenConnectionAsync();
        await using var command = new NpgsqlCommand($"""
            SELECT format_type(atttypid, atttypmod) FROM pg_attribute
            WHERE attrelid = 'inventario.maintenance_records'::regclass AND attname = '{column}' AND NOT attisdropped
            """, connection);
        return await command.ExecuteScalarAsync() as string;
    }

    private static async Task<string> VersionsAsync(PostgresDatabase db)
    {
        await using var connection = await db.OpenConnectionAsync();
        await using var command = new NpgsqlCommand("""
            SELECT coalesce(string_agg(maintenance_record_id || ':' || status || ':' || version, ',' ORDER BY maintenance_record_id), '')
            FROM inventario.maintenance_records
            """, connection);
        return (string)(await command.ExecuteScalarAsync())!;
    }

    private static async Task<(string Status, bool StartedEqPerformed, string IncidentId, string Cost)> RowAsync(
        PostgresDatabase db, long id)
    {
        await using var connection = await db.OpenConnectionAsync();
        await using var command = new NpgsqlCommand($"""
            SELECT status, coalesce(started_at = performed_at, false),
                   coalesce(incident_id::text, ''), coalesce(cost::text, '')
            FROM inventario.maintenance_records WHERE maintenance_record_id = {id}
            """, connection);
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        return (reader.GetString(0), reader.GetBoolean(1), reader.GetString(2), reader.GetString(3));
    }

    private static async Task AssertRejectsAsync(PostgresDatabase db, string sql, string constraint)
    {
        var ex = await Assert.ThrowsAsync<PostgresException>(() => db.ExecuteAsync(sql));
        Assert.Equal("23514", ex.SqlState);
        Assert.Equal(constraint, ex.ConstraintName);
    }
}
