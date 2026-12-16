namespace TecnmInventario.Api.Core.Entities;

/// <summary>
/// Una pregunta a Tecsito (tabla assistant_usage, scripts/add-assistant-usage.sql). Sin el texto de la pregunta ni de la
/// respuesta. Mapeo manual en TecnmInventarioDbContext.Custom.cs. CreatedAt es la fecha de la pregunta.
/// </summary>
public partial class AssistantUsage
{
    public long UsageId { get; set; }

    public long UserId { get; set; }

    public string RoleCode { get; set; } = null!;

    public int Tokens { get; set; }

    public string? Model { get; set; }

    /// <summary>Nombres de las herramientas usadas, separados por coma.</summary>
    public string? Tools { get; set; }

    public int Rounds { get; set; }

    public int DurationMs { get; set; }

    public bool FromCache { get; set; }

    public bool HadError { get; set; }

    public DateTime CreatedAt { get; set; }

    public long? CreatedBy { get; set; }

    public DateTime UpdatedAt { get; set; }

    public long? UpdatedBy { get; set; }

    public bool IsActive { get; set; } = true;

    public bool IsDeleted { get; set; }

    public DateTime? DeletedAt { get; set; }

    public long? DeletedBy { get; set; }

    public int Version { get; set; }

    public virtual AppUser User { get; set; } = null!;
}
