using Mediator;
using TecnmInventario.Api.Common.Behaviors;

namespace TecnmInventario.Api.Features.Software.OperatingSystems.RegisterAssetOs;

/// <summary>
/// Registra el SO que tiene ahora el equipo (instalación o actualización). El anterior queda como
/// historial (is_current = false). <paramref name="InstalledAt"/> opcional; por defecto, ahora.
/// </summary>
public sealed record RegisterAssetOsCommand(long AssetId, string OsName, string? OsVersion, DateTime? InstalledAt)
    : ICommand<RegisterAssetOsResponse>, ITransactionalCommand;
