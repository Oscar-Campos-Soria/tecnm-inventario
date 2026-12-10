using System.Globalization;

namespace TecnmCli.Tui;

/// <summary>Resumen y lista de los respaldos que hay en disco.</summary>
internal static class BackupDashboard
{
    /// <summary>"20261209-005356" → "2026-12-09 00:53"; si el nombre no es una fecha se deja tal cual.</summary>
    public static string Date(string stamp) =>
        DateTime.TryParseExact(stamp, "yyyyMMdd-HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) : stamp;

    public static string Size(long bytes) => bytes >= 1024 * 1024
        ? string.Create(CultureInfo.InvariantCulture, $"{bytes / 1024.0 / 1024.0:0.0} MB") : $"{bytes / 1024} KB";

    public static List<Note> Summary(IReadOnlyList<BackupInfo> backups, bool scheduled) =>
    [
        new($"{backups.Count} en database/backups/ ({Size(backups.Sum(b => b.Bytes))})", Tone.Strong),
        new(backups.Count == 0 ? "Último: ninguno" : $"Último: {Date(backups[0].Stamp)}", backups.Count == 0 ? Tone.Warning : Tone.Text),
        new(scheduled ? "Diario: programado (02:00)" : "Diario: no programado", scheduled ? Tone.Text : Tone.Warning),
        new($"Se conservan los últimos {BackupFiles.Keep}.", Tone.Muted),
    ];

    /// <summary>Respaldo elegido para restaurar, o null si se regresa.</summary>
    public static string? Choose(IReadOnlyList<BackupInfo> backups, bool scheduled)
    {
        var items = backups.Select((b, i) => new MenuItem((i + 1).ToString(CultureInfo.InvariantCulture),
                $"{Date(b.Stamp)}  {Size(b.Bytes)}", "Del más nuevo al más viejo", $"restore --backup {b.Stamp} --yes",
                b.HasDocuments ? "Base de datos y documentos." : "Solo la base de datos: no trae documentos.", Danger: true))
            .Append(new MenuItem("0", "Regresar", " ")).ToList();
        var key = Ui.Choose("Restaurar un respaldo", items, Summary(backups, scheduled), "Respaldos");
        return int.TryParse(key, out var n) && n >= 1 && n <= backups.Count ? backups[n - 1].Stamp : null;
    }
}
