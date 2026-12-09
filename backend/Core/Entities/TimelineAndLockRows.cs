namespace TecnmInventario.Api.Core.Entities;

/// <summary>Fila de la vista v_asset_timeline_refs: evento de audit_log que menciona al activo <see cref="AssetKey"/>.</summary>
public sealed class AssetTimelineRef
{
    public long AuditLogId { get; set; }

    public string AssetKey { get; set; } = null!;
}

/// <summary>Fila de la vista v_incident_timeline_refs: evento de audit_log que menciona al incidente <see cref="IncidentKey"/>.</summary>
public sealed class IncidentTimelineRef
{
    public long AuditLogId { get; set; }

    public string IncidentKey { get; set; } = null!;
}

/// <summary>Resultado de la función lock_asset_row (fila del activo ya bloqueada).</summary>
public sealed class LockedAssetRowResult
{
    public long AssetId { get; set; }

    public long AssetStatusId { get; set; }

    public string AssetStatusCode { get; set; } = null!;

    public int Version { get; set; }
}

/// <summary>Resultado de la función lock_software_license.</summary>
public sealed class LockedLicenseRow
{
    public long LicenseId { get; set; }
}
