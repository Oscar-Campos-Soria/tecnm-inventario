using TecnmInventario.Api.Core.Contracts;

namespace TecnmInventario.Api.Core.Entities;

/// <summary>
/// Permiso extra de un usuario además de los de su rol (scripts/add-user-permission-grants.sql).
/// Vigente si no está borrado y ExpiresAt es nulo o futuro. Mapeo a mano en TecnmInventarioDbContext.Custom.cs.
/// </summary>
public class UserPermissionGrant : ISoftDeletable
{
    public long UserPermissionGrantId { get; set; }
    public long UserId { get; set; }
    public long PermissionId { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
    public long? CreatedBy { get; set; }
    public DateTime UpdatedAt { get; set; }
    public long? UpdatedBy { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public long? DeletedBy { get; set; }
    public int Version { get; set; }

    public virtual AppUser User { get; set; } = null!;
    public virtual Permission Permission { get; set; } = null!;
    public virtual AppUser? CreatedByNavigation { get; set; }
}
