using Mediator;
using TecnmInventario.Api.Common.Behaviors;

namespace TecnmInventario.Api.Features.Users.RevokePermission;

/// <summary>Retirar una delegación (baja lógica, auditada).</summary>
public sealed record RevokePermissionCommand(long UserId, long GrantId, int ExpectedVersion)
    : ICommand<RevokePermissionResponse>, ITransactionalCommand;

public sealed record RevokePermissionResponse(long GrantId, long UserId);
