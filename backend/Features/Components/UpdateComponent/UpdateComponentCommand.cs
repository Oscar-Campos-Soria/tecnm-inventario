using Mediator;
using TecnmInventario.Api.Common.Behaviors;

namespace TecnmInventario.Api.Features.Components.UpdateComponent;

/// <summary>Corrige descripción, serie o fecha de instalación de un componente instalado (no es un reemplazo).</summary>
public sealed record UpdateComponentCommand(
    long AssetId,
    long AssetComponentId,
    int ExpectedVersion,
    string? Description,
    string? SerialNumber,
    DateTime InstalledAt) : ICommand<ComponentWriteResponse>, ITransactionalCommand;
