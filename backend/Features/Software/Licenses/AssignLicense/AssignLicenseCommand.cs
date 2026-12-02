using Mediator;
using TecnmInventario.Api.Common.Behaviors;

namespace TecnmInventario.Api.Features.Software.Licenses.AssignLicense;

/// <summary>Asigna la licencia a un equipo (AssetId) o a una persona (UserId): exactamente uno.</summary>
public sealed record AssignLicenseCommand(long LicenseId, long? AssetId, long? UserId = null)
    : ICommand<AssignLicenseResponse>, ITransactionalCommand;
