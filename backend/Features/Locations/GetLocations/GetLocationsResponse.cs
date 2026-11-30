namespace TecnmInventario.Api.Features.Locations.GetLocations;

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
