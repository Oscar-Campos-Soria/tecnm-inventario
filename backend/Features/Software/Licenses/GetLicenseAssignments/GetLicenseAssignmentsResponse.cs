namespace TecnmInventario.Api.Features.Software.Licenses.GetLicenseAssignments;

/// <summary>Asignación a un equipo (Asset*) o a una persona (User*): exactamente uno de los dos.</summary>
public sealed record GetLicenseAssignmentsResponse(
    long LicenseAssignmentId,
    long? AssetId,
    string? InventoryCode,
    string? Hostname,
    string? LocationName,
    long? UserId,
    string? UserFullName,
    string? Username,
    DateTime AssignedAt,
    DateTime? EndedAt,
    int Version);
