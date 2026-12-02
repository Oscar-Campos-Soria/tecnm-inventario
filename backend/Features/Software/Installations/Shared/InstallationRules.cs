using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Core.Entities;
using TecnmInventario.Api.Data;

namespace TecnmInventario.Api.Features.Software.Installations.Shared;

internal static class InstallationRules
{
    public static object Snapshot(AssetSoftware i) => new
    {
        i.AssetId,
        i.SoftwareId,
        i.VersionInstalled,
        i.InstalledAt,
        i.IsCurrent,
        i.Version
    };
}
