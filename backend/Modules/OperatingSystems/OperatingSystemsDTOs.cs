using TecnmInventario.Api.Common.Behaviors;

namespace TecnmInventario.Api.Modules.OperatingSystems;

/// <summary>Sistemas operativos del equipo; sin historial, solo el vigente.</summary>
public sealed record GetAssetOsQuery(long AssetId, bool IncludeHistory);

public sealed record GetAssetOsResponse(
    long AssetOsHistoryId, string OsName, string? OsVersion, DateTime InstalledAt, bool IsCurrent, int Version);

/// <summary>
/// Registra el SO que tiene ahora el equipo (instalación o actualización). El anterior queda como
/// historial (is_current = false). <paramref name="InstalledAt"/> opcional; por defecto, ahora.
/// </summary>
public sealed record RegisterAssetOsCommand(long AssetId, string OsName, string? OsVersion, DateTime? InstalledAt);

public sealed record RegisterAssetOsResponse(long AssetOsHistoryId, long? PreviousAssetOsHistoryId, int Version);
