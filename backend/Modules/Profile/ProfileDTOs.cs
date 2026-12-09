
namespace TecnmInventario.Api.Modules.Profile;

public sealed record GetProfileQuery;

public sealed record GetProfileResponse(
    long UserId,
    string Username,
    string Email,
    string FirstName,
    string LastName,
    string RoleName);
