using TecnmInventario.Api.Common.Pagination;
using TecnmInventario.Api.Common.Pdf;

namespace TecnmInventario.Api.Modules.Assets;

public sealed record CreateAssetAssignmentCommand(
    long AssetId,
    int ExpectedVersion,
    long AssignedTo,
    long AssignmentTypeId,
    long? LocationId,
    DateTime? AssignedAt,
    string? Notes);

public sealed record CreateAssetAssignmentResponse(
    long AssetAssignmentId,
    long AssetId,
    long AssignedTo,
    DateTime AssignedAt,
    int AssetVersion);

public sealed record EndAssetAssignmentCommand(
    long AssetId,
    int ExpectedVersion,
    long AssetAssignmentId);

public sealed record EndAssetAssignmentResponse(
    long AssetAssignmentId,
    DateTime ReturnedAt,
    int AssetVersion);

public sealed record GetAssetAssignmentsQuery(long AssetId);

public sealed record GetAssetAssignmentsResponse(
    long AssetAssignmentId,
    long AssignedTo,
    string AssignedToUsername,
    long AssignmentTypeId,
    string AssignmentTypeCode,
    string AssignmentTypeName,
    long? LocationId,
    string? LocationName,
    DateTime AssignedAt,
    DateTime? ReturnedAt,
    bool IsActive,
    string? Notes);

public sealed record CreateAssetCommand(
    string InventoryCode,
    long AssetTypeId,
    long? ManufacturerId,
    long? ModelId,
    long? CurrentLocationId,
    string? SerialNumber,
    string? Hostname,
    string? Notes);

public sealed record CreateAssetResponse(
    long AssetId,
    string InventoryCode,
    string AssetTypeCode,
    string StatusCode);

public sealed record GetAssetByIdQuery(long AssetId);

public sealed record GetAssetByIdResponse(
    long AssetId,
    string InventoryCode,
    string AssetTypeCode,
    string StatusCode,
    string? ManufacturerName,
    string? ModelName,
    long? CurrentLocationId,
    string? SerialNumber,
    string? Hostname,
    string? Notes,
    int Version);

public sealed record GetAssetLabelsQuery(IReadOnlyList<long> AssetIds);

public sealed record GetAssetsQuery(
    int PageNumber,
    int PageSize,
    // Texto libre: código de inventario, serie, hostname o serie de un componente instalado.
    string? Search = null,
    string? StatusCode = null,
    long? AssetTypeId = null,
    // Incluye las sub-ubicaciones (edificio -> plantas -> salones).
    long? LocationId = null,
    // Los dados de baja se ocultan salvo que se pidan.
    bool IncludeDisposed = false,
    long? ManufacturerId = null);

public sealed record GetAssetsResponse(
    long AssetId,
    string InventoryCode,
    string? SerialNumber,
    string? Hostname,
    int Version,
    string AssetTypeName,
    string StatusCode,
    string StatusName,
    long? LocationId,
    string? LocationName,
    string? ManufacturerName = null,
    string? ModelName = null);

/// <summary>
/// Equipos con asignación vigente del usuario que pregunta ("Mis equipos"). Cada quien ve solo lo suyo,
/// sin assets.view: así el usuario general reporta fallas de su equipo sin ver el inventario completo.
/// </summary>
public sealed record GetMyAssetsQuery;

/// <summary>Tarjeta de "Mis equipos": datos básicos, la asignación y los tickets que el usuario levantó sobre ese equipo.</summary>
public sealed record MyAssetResponse(
    long AssetId,
    string InventoryCode,
    string AssetTypeName,
    string? ManufacturerName,
    string? ModelName,
    string? SerialNumber,
    string StatusCode,
    string StatusName,
    string? LocationName,
    string AssignmentTypeName,
    DateTime AssignedAt,
    IReadOnlyList<MyAssetTicket> Tickets);

public sealed record MyAssetTicket(long TicketId, string Title, string Status, DateTime CreatedAt);

public sealed record CreateAssetMovementCommand(
    long AssetId,
    int ExpectedVersion,
    long ToLocationId,
    long MovementReasonId,
    DateTime? MovedAt,
    string? Notes);

public sealed record CreateAssetMovementResponse(
    long AssetMovementId,
    long AssetId,
    long? FromLocationId,
    long ToLocationId,
    DateTime MovedAt,
    int AssetVersion);

public sealed record GetAssetMovementsQuery(
    long AssetId,
    int PageNumber,
    int PageSize);

public sealed record GetAssetMovementsResponse(
    long AssetMovementId,
    long? FromLocationId,
    string? FromLocationName,
    long ToLocationId,
    string ToLocationName,
    long MovementReasonId,
    string MovementReasonCode,
    string MovementReasonName,
    long MovedBy,
    string MovedByUsername,
    DateTime MovedAt,
    string? Notes);

public sealed record UpdateAssetStatusCommand(
    long AssetId,
    int ExpectedVersion,
    string NewStatusCode,
    string Reason);

public sealed record UpdateAssetStatusResponse(long AssetId, string StatusCode, int Version);

// InventoryCode NO es editable: es la identidad administrativa estable del
// activo (independiente de ubicación), no un campo de metadatos.
// CurrentLocationId tampoco: la ubicación solo cambia mediante asset_movements.
public sealed record UpdateAssetCommand(
    long AssetId,
    int ExpectedVersion,
    long? ManufacturerId,
    long? ModelId,
    string? SerialNumber,
    string? Hostname,
    string? Notes);

public sealed record UpdateAssetResponse(long AssetId, int Version);
