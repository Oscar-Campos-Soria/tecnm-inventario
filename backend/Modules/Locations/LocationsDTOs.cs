
namespace TecnmInventario.Api.Modules.Locations;

public sealed record CreateLocationCommand(
    string Code,
    string Name,
    long LocationTypeId,
    long? ParentLocationId);

public sealed record CreateLocationResponse(long LocationId, string Code, int Version);

public sealed record DeleteLocationCommand(long LocationId, int ExpectedVersion);

public sealed record DeleteLocationResponse(long LocationId, bool Deleted);

public sealed record GetLocationByIdQuery(long LocationId);

public sealed record GetLocationByIdResponse(
    long LocationId,
    string Code,
    string Name,
    string LocationTypeCode,
    long? ParentLocationId,
    IReadOnlyList<string> Breadcrumb,
    int Version);

public sealed record GetLocationsQuery;

/// <summary>
/// AssetCount / AttentionCount: activos vigentes (sin bajas) que están directamente aquí y cuántos de ellos
/// tienen falla o están en mantenimiento. Null si quien consulta no tiene assets.view.
/// </summary>
public sealed record GetLocationsResponse(
    long LocationId,
    string Code,
    string Name,
    string LocationTypeCode,
    long? ParentLocationId,
    int Version,
    int? AssetCount = null,
    int? AttentionCount = null);

// Code NO es editable: es el identificador estable de la ubicación, igual
// criterio que InventoryCode en Assets.
public sealed record UpdateLocationCommand(
    long LocationId,
    int ExpectedVersion,
    string Name,
    long LocationTypeId,
    long? ParentLocationId);

public sealed record UpdateLocationResponse(long LocationId, int Version);
