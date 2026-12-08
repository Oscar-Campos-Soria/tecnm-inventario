namespace TecnmInventario.Api.Core.Entities;

/// <summary>
/// Código de un solo uso para abrir la CLI `tecnm` (tabla cli_auth_codes, scripts/add-cli-auth-codes.sql).
/// Solo se guarda el SHA-256 del código. Mapeo manual en TecnmInventarioDbContext.Custom.cs.
/// </summary>
public partial class CliAuthCode
{
    public long CliAuthCodeId { get; set; }

    public long UserId { get; set; }

    public string CodeHash { get; set; } = null!;

    public DateTime ExpiresAt { get; set; }

    public DateTime? UsedAt { get; set; }

    public DateTime CreatedAt { get; set; }
}
