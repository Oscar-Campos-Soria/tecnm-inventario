namespace TecnmInventario.Api.Features.Software.OperatingSystems.RegisterAssetOs;

public sealed record RegisterAssetOsResponse(long AssetOsHistoryId, long? PreviousAssetOsHistoryId, int Version);
