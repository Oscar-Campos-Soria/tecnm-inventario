namespace TecnmInventario.Api.Common.Security;

/// <summary>Sesión central de LoginControl ligada a la sesión del inventario (contrato sección 6).</summary>
public sealed record CentralSession(Guid UserId, Guid SessionId, DateTimeOffset ExpiresAt)
{
    // Claims del JWT de acceso: así cada petición sabe qué sesión central validar sin consultar la BD.
    public const string UserClaim = "cuid";
    public const string SessionClaim = "csid";
    public const string ExpiresClaim = "cexp";

    public static CentralSession? FromClaims(Func<string, string?> claim)
        => Guid.TryParse(claim(UserClaim), out var user) && Guid.TryParse(claim(SessionClaim), out var session)
            && DateTimeOffset.TryParse(claim(ExpiresClaim), null, System.Globalization.DateTimeStyles.RoundtripKind, out var expires)
            ? new CentralSession(user, session, expires) : null;
}
