using Npgsql;

namespace TecnmInventario.Api.Tests.Integration;

// ═══════════════════════════════════════════════════════════════════════════
// C3: database.sql es el esquema autoritativo. Una instalación nueva que solo
// ejecuta database.sql debe tener en app_users lo mismo que deja
// scripts/add-sso-auth-source.sql en una base existente (auth_source,
// welcome_seen, password_hash nullable y app_users_auth_source_hash_chk).
// Se compara contra la plantilla de los tests (database.sql + scripts).
// ═══════════════════════════════════════════════════════════════════════════

[Trait("Category", "Integration")]
public sealed class DatabaseSqlSsoSchemaTests : PostgresTestBase
{
    public DatabaseSqlSsoSchemaTests(PostgresContainerFixture fixture)
        : base(fixture) { }

    private const string ColumnsSql = """
        SELECT column_name || '|' || data_type || '|' || coalesce(character_maximum_length::text, '') || '|'
               || is_nullable || '|' || coalesce(column_default, '')
        FROM information_schema.columns
        WHERE table_schema = 'inventario' AND table_name = 'app_users'
          AND column_name IN ('password_hash', 'auth_source', 'welcome_seen')
        ORDER BY column_name
        """;

    private const string CheckSql = """
        SELECT coalesce(string_agg(pg_get_constraintdef(oid), ' ; '), '')
        FROM pg_constraint
        WHERE conname = 'app_users_auth_source_hash_chk' AND conrelid = 'inventario.app_users'::regclass
        """;

    [DockerFact]
    public async Task DatabaseSqlSolo_AppUsers_IgualQueConElScriptDeSso()
    {
        // Referencia: la plantilla (database.sql + add-sso-auth-source.sql, entre otros).
        await using var reference = await CreateDatabaseAsync();
        var expectedColumns = await ReadAsync(reference.ConnectionString, ColumnsSql);
        var expectedCheck = (await ReadAsync(reference.ConnectionString, CheckSql)).Single();

        Assert.Equal(
            [
                "auth_source|character varying|16|NO|'password'::character varying",
                "password_hash|text||YES|",
                "welcome_seen|boolean||NO|true",
            ],
            expectedColumns);
        Assert.Contains("auth_source", expectedCheck);

        // Base vacía con SOLO database.sql.
        var name = $"c3_dbsql_{Guid.NewGuid():N}"[..30];
        var admin = await Fixture.GetAdminConnectionStringAsync();
        var target = new NpgsqlConnectionStringBuilder(admin) { Database = name, Pooling = false }.ConnectionString;
        await ExecuteAsync(admin, $"CREATE DATABASE \"{name}\"");
        try
        {
            var sql = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Sql", "database.sql"));
            await ExecuteAsync(target, sql);

            Assert.Equal(expectedColumns, await ReadAsync(target, ColumnsSql));
            Assert.Equal(expectedCheck, (await ReadAsync(target, CheckSql)).Single());

            // Y el script sigue siendo idempotente sobre una base creada con el database.sql nuevo.
            var script = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Sql", "add-sso-auth-source.sql"));
            await ExecuteAsync(target, script);
            Assert.Equal(expectedColumns, await ReadAsync(target, ColumnsSql));
            Assert.Equal(expectedCheck, (await ReadAsync(target, CheckSql)).Single());
        }
        finally
        {
            await ExecuteAsync(admin, $"DROP DATABASE IF EXISTS \"{name}\" WITH (FORCE)");
        }
    }

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection) { CommandTimeout = 120 };
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<List<string>> ReadAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<string>();
        while (await reader.ReadAsync()) rows.Add(reader.GetString(0));
        return rows;
    }
}
