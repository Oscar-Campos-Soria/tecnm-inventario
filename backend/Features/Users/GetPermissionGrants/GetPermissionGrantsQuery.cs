using Mediator;

namespace TecnmInventario.Api.Features.Users.GetPermissionGrants;

public sealed record GetPermissionGrantsQuery(long UserId) : IQuery<GetPermissionGrantsResponse>;
