using System.Text.Json;
using TecnmInventario.Api.Core.Entities;

namespace TecnmInventario.Api.Features.History.Shared;

/// <summary>
/// Un cambio en la vida de un incidente o ticket, legible y sin el snapshot crudo: solo estado, asignado y la nota
/// (diagnóstico, solución, resolución o motivo) y la prioridad. Source es la tabla de origen ("incidents", "tickets", "maintenances"...).
/// </summary>
public sealed record ActivityEvent(
    long Id,
    DateTime At,
    string Source,
    string Action,
    string? PerformedBy,
    string? Status,
    string? AssignedTo,
    string? Priority,
    string? Note);

public static class ActivityEvents
{
    // Lista cerrada: nada fuera de estas claves sale del servidor.
    private static readonly string[] NoteKeys = ["Solution", "Resolution", "Diagnosis", "Reason"];

    public static ActivityEvent From(AuditLog row, string? performedBy)
    {
        string? status = null, assignedTo = null, priority = null, note = null;
        if (row.NewData is { Length: > 0 } json)
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Object)
            {
                status = Text(root, "Status");
                assignedTo = Text(root, "AssignedToUsername");
                priority = Text(root, "Priority");
                note = NoteKeys.Select(k => Text(root, k)).FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
            }
        }
        return new ActivityEvent(row.AuditLogId, row.PerformedAt, row.TableName, row.Action, performedBy, status, assignedTo, priority, note);
    }

    private static string? Text(JsonElement root, string key) =>
        root.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
