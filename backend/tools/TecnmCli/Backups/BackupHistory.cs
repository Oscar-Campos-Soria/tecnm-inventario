using System.Text;
using System.Text.Json;

namespace TecnmCli.Backups;

/// <summary>Job: punto|sync|verify|test-restore|gc. Outcome: hecho|sin-cambios|pospuesto|omitido|pendiente|error|dañado.</summary>
internal sealed record HistoryEntry(DateTimeOffset At, string Job, string Outcome, string? PointId, string? Detail, double? CpuSeconds, long? Bytes);

/// <summary>Historial en JSON Lines: una línea por corrida; las líneas que no parsean (corte a medias) se ignoran.</summary>
internal sealed class BackupHistory(string path)
{
    private static readonly JsonSerializerOptions Opts = new(JsonSerializerDefaults.Web);

    public void Append(HistoryEntry e)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var fs = new FileStream(path, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read);
        var prefix = "";
        if (fs.Length > 0)
        {
            using var r = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            r.Seek(-1, SeekOrigin.End);
            if (r.ReadByte() != '\n') prefix = "\n"; // una línea cortada no debe pegarse con la siguiente
        }
        fs.Seek(0, SeekOrigin.End);
        var bytes = new UTF8Encoding(false).GetBytes(prefix + JsonSerializer.Serialize(e, Opts) + "\n");
        fs.Write(bytes, 0, bytes.Length);
        fs.Flush(true);
    }

    public IReadOnlyList<HistoryEntry> Read()
    {
        if (!File.Exists(path)) return [];
        var list = new List<HistoryEntry>();
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var sr = new StreamReader(fs);
        string? line;
        while ((line = sr.ReadLine()) is not null)
        {
            try
            {
                var e = JsonSerializer.Deserialize<HistoryEntry>(line, Opts);
                if (e is not null && e.Job is not null && e.Outcome is not null) list.Add(e);
            }
            catch (JsonException) { }
        }
        return list;
    }
}
