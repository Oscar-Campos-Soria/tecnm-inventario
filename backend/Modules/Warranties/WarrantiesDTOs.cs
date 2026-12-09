
namespace TecnmInventario.Api.Modules.Warranties;

public sealed record CreateAssetWarrantyCommand(
    long AssetId,
    long? SupplierId,
    string? WarrantyNumber,
    DateOnly? StartsOn,
    DateOnly? EndsOn,
    string? Coverage,
    string? Terms);

public sealed record CreateAssetWarrantyResponse(long WarrantyId, long AssetId, int Version);

public sealed record DeleteAssetWarrantyCommand(long WarrantyId, int ExpectedVersion);

public sealed record DeleteAssetWarrantyResponse(long WarrantyId, bool Deleted);

public sealed record GetWarrantiesByAssetQuery(long AssetId);

public sealed record GetWarrantiesByAssetResponse(
    long WarrantyId,
    long? SupplierId,
    string? WarrantyNumber,
    DateOnly? StartsOn,
    DateOnly? EndsOn,
    string? Coverage,
    int Version);
