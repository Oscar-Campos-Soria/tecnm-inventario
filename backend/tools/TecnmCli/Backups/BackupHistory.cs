namespace TecnmCli.Backups;

/// <summary>Job: punto|sync|verify|test-restore|gc|continuo. Outcome: hecho|sin-cambios|pospuesto|omitido|pendiente|error|dañado.</summary>
internal sealed record HistoryEntry(DateTimeOffset At, string Job, string Outcome, string? PointId, string? Detail, double? CpuSeconds, long? Bytes);

/// <summary>Historial en JSON Lines: una línea por corrida; las líneas que no parsean (corte a medias) se ignoran.</summary>
internal sealed class BackupHistory(string path)
{
    public void Append(HistoryEntry e) => JsonLines.Append(path, e);

    public IReadOnlyList<HistoryEntry> Read() => JsonLines.Read<HistoryEntry>(path, e => e.Job is not null && e.Outcome is not null);
}
