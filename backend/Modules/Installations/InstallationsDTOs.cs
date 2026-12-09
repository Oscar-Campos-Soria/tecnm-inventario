using TecnmInventario.Api.Common.Behaviors;

namespace TecnmInventario.Api.Modules.Installations;

/// <param name="IncludeHistory">También las instalaciones anteriores (versiones reemplazadas o desinstaladas).</param>
public sealed record GetAssetSoftwareQuery(long AssetId, bool IncludeHistory);

public sealed record GetAssetSoftwareResponse(
    long AssetSoftwareId,
    long SoftwareId,
    string SoftwareName,
    string? SoftwareVendor,
    string? VersionInstalled,
    DateTime InstalledAt,
    bool IsCurrent,
    bool HasActiveLicense,
    int Version);

/// <param name="InstalledAt">Opcional; por defecto, ahora.</param>
public sealed record InstallSoftwareCommand(
    long AssetId, long SoftwareId, string? VersionInstalled, DateTime? InstalledAt);

/// <param name="ReplacedAssetSoftwareId">Instalación anterior del mismo programa que dejó de estar vigente.</param>
public sealed record InstallSoftwareResponse(
    long AssetSoftwareId, long AssetId, long SoftwareId, string? VersionInstalled,
    long? ReplacedAssetSoftwareId, int Version);

public sealed record UninstallSoftwareCommand(long AssetId, long AssetSoftwareId, int ExpectedVersion);

/// <param name="HasActiveLicense">El equipo sigue ocupando una licencia de este programa; liberarla es aparte.</param>
public sealed record UninstallSoftwareResponse(long AssetSoftwareId, bool HasActiveLicense, int Version);
