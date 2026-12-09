using TecnmInventario.Api.Common.Behaviors;

namespace TecnmInventario.Api.Modules.Components;

/// <param name="InstalledAt">Opcional; por defecto, ahora.</param>
public sealed record AddComponentCommand(
    long AssetId, long ComponentTypeId, string? Description, string? SerialNumber, DateTime? InstalledAt);

/// <summary>Borrado lógico de un componente capturado por error (no es un retiro).</summary>
public sealed record DeleteComponentCommand(long AssetId, long AssetComponentId, int ExpectedVersion);

/// <param name="IncludeRemoved">También los retirados o reemplazados (historial).</param>
public sealed record GetAssetComponentsQuery(long AssetId, bool IncludeRemoved);

public sealed record GetAssetComponentsResponse(
    long AssetComponentId,
    long ComponentTypeId,
    string ComponentTypeCode,
    string ComponentTypeName,
    string? Description,
    string? SerialNumber,
    DateTime InstalledAt,
    DateTime? RemovedAt,
    int Version);

/// <param name="RemovedAt">Opcional; por defecto, ahora.</param>
public sealed record RemoveComponentCommand(long AssetId, long AssetComponentId, int ExpectedVersion, DateTime? RemovedAt);

/// <param name="ReplacedAt">Fecha del cambio: retiro del anterior e instalación del nuevo. Por defecto, ahora.</param>
public sealed record ReplaceComponentCommand(
    long AssetId, long AssetComponentId, int ExpectedVersion,
    string? Description, string? SerialNumber, DateTime? ReplacedAt);

/// <param name="ReplacedAssetComponentId">Solo al reemplazar: el componente que quedó retirado.</param>
public sealed record ComponentWriteResponse(long AssetComponentId, int Version, long? ReplacedAssetComponentId = null);

/// <summary>Corrige descripción, serie o fecha de instalación de un componente instalado (no es un reemplazo).</summary>
public sealed record UpdateComponentCommand(
    long AssetId,
    long AssetComponentId,
    int ExpectedVersion,
    string? Description,
    string? SerialNumber,
    DateTime InstalledAt);
