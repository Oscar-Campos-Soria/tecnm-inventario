using System.Text;

namespace TecnmCli;

/// <summary>
/// Datos de prueba del sandbox: activos falsos generados dentro de Postgres (generate_series, sin librerías) en la BD
/// de DESARROLLO (contenedor tecnm_inventario_db, nunca producción). Todos llevan el código SBX-###### y la nota
/// "sandbox": el borrado solo toca esos, los activos reales de desarrollo quedan.
/// </summary>
internal static class SandboxData
{
    public const string Container = "tecnm_inventario_db";
    public const string Prefix = "SBX-";
    public const int DefaultCount = 100_000;
    public const int MaxCount = 1_000_000;

    // Tipos, estados, fabricantes, modelos y ubicaciones se toman al azar de los que ya existen: sin inventar catálogos.
    // ON CONFLICT: repetir con un número mayor solo agrega los que faltan.
    private const string SeedSql = """
        SET search_path TO inventario, public;
        WITH c AS (
          SELECT (SELECT array_agg(asset_type_id) FROM asset_types WHERE NOT is_deleted) AS t,
                 (SELECT array_agg(asset_status_id) FROM asset_statuses) AS s,
                 (SELECT array_agg(manufacturer_id) FROM manufacturers WHERE NOT is_deleted) AS m,
                 (SELECT array_agg(model_id) FROM models WHERE NOT is_deleted) AS d,
                 (SELECT array_agg(location_id) FROM locations WHERE NOT is_deleted) AS l
        )
        INSERT INTO assets (inventory_code, asset_type_id, asset_status_id, manufacturer_id, model_id,
                            current_location_id, serial_number, hostname, notes, created_at)
        SELECT 'SBX-' || lpad(g::text, 6, '0'),
               c.t[1 + floor(random() * cardinality(c.t))::int],
               c.s[1 + floor(random() * cardinality(c.s))::int],
               c.m[1 + floor(random() * cardinality(c.m))::int],
               c.d[1 + floor(random() * cardinality(c.d))::int],
               c.l[1 + floor(random() * cardinality(c.l))::int],
               upper(substr(md5(g::text || 'sbx'), 1, 12)),
               'sbx-eq-' || lpad(g::text, 6, '0'),
               'sandbox',
               now() - (random() * interval '900 days')
        FROM c, generate_series(1, :n) AS g
        WHERE cardinality(c.t) > 0 AND cardinality(c.s) > 0
        ON CONFLICT (inventory_code) DO NOTHING;
        SELECT count(*) FROM assets WHERE inventory_code LIKE 'SBX-%';
        """;

    private const string ClearSql = """
        SET search_path TO inventario, public;
        DELETE FROM assets WHERE inventory_code LIKE 'SBX-%' AND notes = 'sandbox';
        SELECT count(*) FROM assets WHERE inventory_code LIKE 'SBX-%';
        """;

    private const string CountSql = "SET search_path TO inventario, public; SELECT count(*) FROM assets WHERE inventory_code LIKE 'SBX-%';";

    public static bool Seed(int count)
    {
        Ui.Title("Sandbox: cargar datos de prueba");
        if (count is < 1 or > MaxCount) throw CliException.Usage($"--count: de 1 a {MaxCount}.");
        if (!Ready()) return false;
        var before = Count();
        var (code, output) = Run(SeedSql, count);
        if (code != 0) { Ui.Error(output.Trim()); return false; }
        var after = LastNumber(output);
        Ui.Ok($"{after - before} activos de prueba nuevos ({after} en total, códigos {Prefix}000001 en adelante).");
        if (after == before && count > 0) Ui.Warn("No se agregó nada: ya existían, o la BD no tiene tipos y estados de activo (corre los seeds).");
        return true;
    }

    public static bool Clear()
    {
        Ui.Title("Sandbox: borrar datos de prueba");
        if (!Ready()) return false;
        var before = Count();
        var (code, output) = Run(ClearSql, 0);
        if (code != 0)
        {
            Ui.Error("No se pudieron borrar: algunos activos de prueba ya tienen historial (movimientos, tickets…).");
            Ui.Info(output.Trim());
            return false;
        }
        Ui.Ok($"{before - LastNumber(output)} activos de prueba borrados. Los activos reales de desarrollo no se tocaron.");
        return true;
    }

    public static int Count() => Run(CountSql, 0) is { Code: 0 } r ? LastNumber(r.Output) : 0;

    private static bool Ready()
    {
        if (Shell.Capture("docker", ["inspect", "-f", "{{.State.Running}}", Container]).Output.Trim() == "true") return true;
        Ui.Error($"La BD de desarrollo ({Container}) no está corriendo: enciéndela con tecnm sandbox.");
        return false;
    }

    private static (int Code, string Output) Run(string sql, int n)
    {
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(sql));
        return Shell.Capture("docker",
            ["exec", "-i", Container, "sh", "-c", $"psql -t -A -q -v ON_ERROR_STOP=1 -v n={n} -U \"$POSTGRES_USER\" -d \"$POSTGRES_DB\""], input);
    }

    private static int LastNumber(string output) =>
        int.TryParse(output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim()).LastOrDefault(), out var n) ? n : 0;
}
