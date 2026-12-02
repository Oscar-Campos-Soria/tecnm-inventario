namespace TecnmInventario.Api.Features.Software.OperatingSystems.GetAssetOs;

public sealed record GetAssetOsResponse(
    long AssetOsHistoryId, string OsName, string? OsVersion, DateTime InstalledAt, bool IsCurrent, int Version);
