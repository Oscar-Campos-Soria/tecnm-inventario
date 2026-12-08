namespace TecnmInventario.Api.Features.Profile.GetProfile;

public sealed record GetProfileResponse(
    long UserId,
    string Username,
    string Email,
    string FirstName,
    string LastName,
    string RoleName);
