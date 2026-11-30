using Mediator;
using TecnmInventario.Api.Common.Behaviors;

namespace TecnmInventario.Api.Features.Users.GrantPermission;

/// <summary>Delegar un permiso a un usuario, además de los de su rol. ExpiresAt nulo = hasta que se retire.</summary>
public sealed record GrantPermissionCommand(long UserId, string PermissionCode, DateTime? ExpiresAt, string? Notes)
    : ICommand<GrantPermissionResponse>, ITransactionalCommand;

public sealed record GrantPermissionRequest(string PermissionCode, DateTime? ExpiresAt, string? Notes);

public sealed record GrantPermissionResponse(long GrantId, long UserId, string PermissionCode, DateTime? ExpiresAt, int Version);
