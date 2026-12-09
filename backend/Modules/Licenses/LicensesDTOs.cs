using TecnmInventario.Api.Common.Behaviors;
using TecnmInventario.Api.Common.Pagination;

namespace TecnmInventario.Api.Modules.Licenses;

/// <summary>Asigna la licencia a un equipo (AssetId) o a una persona (UserId): exactamente uno.</summary>
public sealed record AssignLicenseCommand(long LicenseId, long? AssetId, long? UserId = null);

public sealed record AssignLicenseResponse(
    long LicenseAssignmentId, long LicenseId, long? AssetId, int InUse, int? QuantityPurchased, int Version, long? UserId = null);

/// <param name="QuantityPurchased">Null = sin límite (freeware, licencia de sitio); 0 = sin cupo.</param>
public sealed record CreateLicenseCommand(
    long SoftwareId,
    long LicenseTypeId,
    string? LicenseKey,
    int? QuantityPurchased,
    DateOnly? ValidFrom,
    DateOnly? ValidUntil,
    long? SupplierId,
    string? Notes);

public sealed record CreateLicenseResponse(long LicenseId, long SoftwareId, int Version);

public sealed record DeleteLicenseCommand(long LicenseId, int ExpectedVersion);

public sealed record DeleteLicenseResponse(long LicenseId, bool Deleted);

public sealed record EndLicenseAssignmentCommand(long LicenseAssignmentId, int ExpectedVersion);

public sealed record EndLicenseAssignmentResponse(long LicenseAssignmentId, DateTime EndedAt, int Version);

public sealed record GetLicenseAssignmentsQuery(long LicenseId, int PageNumber, int PageSize, bool OnlyActive);

/// <summary>Asignación a un equipo (Asset*) o a una persona (User*): exactamente uno de los dos.</summary>
public sealed record GetLicenseAssignmentsResponse(
    long LicenseAssignmentId,
    long? AssetId,
    string? InventoryCode,
    string? Hostname,
    string? LocationName,
    long? UserId,
    string? UserFullName,
    string? Username,
    DateTime AssignedAt,
    DateTime? EndedAt,
    int Version);

public sealed record GetLicenseByIdQuery(long LicenseId);

/// <param name="MaskedLicenseKey">Solo los últimos 4 caracteres; la clave completa no sale por la API.</param>
public sealed record GetLicenseByIdResponse(
    long LicenseId,
    long SoftwareId,
    string SoftwareName,
    string? SoftwareVendor,
    long LicenseTypeId,
    string LicenseTypeCode,
    string LicenseTypeName,
    string? MaskedLicenseKey,
    int? QuantityPurchased,
    int InUse,
    int? Available,
    DateOnly? ValidFrom,
    DateOnly? ValidUntil,
    bool IsExpired,
    long? SupplierId,
    string? SupplierName,
    string? Notes,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    int Version);

/// <param name="ExpiringInDays">Solo licencias vigentes que vencen dentro de N días.</param>
public sealed record GetLicensesQuery(
    int PageNumber, int PageSize, long? SoftwareId, int? ExpiringInDays, string? Search);

/// <param name="QuantityPurchased">Null = sin límite de instalaciones.</param>
/// <param name="Available">Null cuando la licencia no tiene límite.</param>
public sealed record GetLicensesResponse(
    long LicenseId,
    long SoftwareId,
    string SoftwareName,
    string? SoftwareVendor,
    string LicenseTypeCode,
    string LicenseTypeName,
    int? QuantityPurchased,
    int InUse,
    int? Available,
    DateOnly? ValidFrom,
    DateOnly? ValidUntil,
    bool IsExpired,
    string? SupplierName,
    int Version);

/// <param name="LicenseKey">Null = conservar la clave actual; texto vacío = quitarla.</param>
public sealed record UpdateLicenseCommand(
    long LicenseId,
    int ExpectedVersion,
    long LicenseTypeId,
    string? LicenseKey,
    int? QuantityPurchased,
    DateOnly? ValidFrom,
    DateOnly? ValidUntil,
    long? SupplierId,
    string? Notes);

public sealed record UpdateLicenseResponse(long LicenseId, int Version);
