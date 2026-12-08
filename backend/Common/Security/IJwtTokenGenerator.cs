using TecnmInventario.Api.Core.Entities;

namespace TecnmInventario.Api.Common.Security;

public interface IJwtTokenGenerator
{
    (string Token, DateTime ExpiresAt) GenerateToken(AppUser user);

    /// <summary>Con sesión central, el token lleva sus claims para validarla en cada petición.</summary>
    (string Token, DateTime ExpiresAt) GenerateToken(AppUser user, CentralSession? central) => GenerateToken(user);
}
