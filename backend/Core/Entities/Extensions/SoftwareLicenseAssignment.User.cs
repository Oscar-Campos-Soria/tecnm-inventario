namespace TecnmInventario.Api.Core.Entities;

// Columna añadida por scripts/add-license-user-assignments.sql. Vive aquí (partial) y se mapea en
// TecnmInventarioDbContext.Custom.cs para no editar el archivo generado (regla 8). Si se vuelve a hacer
// scaffold de software_license_assignments, borrar este archivo y su mapeo en Custom.cs.
public partial class SoftwareLicenseAssignment
{
    /// <summary>Persona que usa la licencia; excluyente con AssetId (CHECK ck_license_assignment_target).</summary>
    public long? UserId { get; set; }

    public virtual AppUser? User { get; set; }
}
