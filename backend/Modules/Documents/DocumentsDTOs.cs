using Microsoft.AspNetCore.Http;

namespace TecnmInventario.Api.Modules.Documents;

/// <summary>
/// ExpectedVersion es la versión del documento que el cliente vio por última
/// vez (ej. la que le devolvió GetDocumentsByOwner). Se usa para el control
/// de concurrencia optimista: si alguien más lo modificó mientras tanto, el
/// Handler falla con 409 en vez de borrar a ciegas sobre un cambio ajeno.
/// </summary>
public sealed record DeleteDocumentCommand(long DocumentId, int ExpectedVersion);

public sealed record DeleteDocumentResponse(long DocumentId, bool Deleted);

public sealed record DownloadDocumentQuery(long DocumentId);

/// <summary>
/// No es un DTO de salida JSON: transporta el stream abierto del archivo
/// hasta el controller, que lo convierte en un FileStreamResult.
/// </summary>
public sealed record DownloadDocumentResult(
    Stream Content,
    string FileName,
    string MimeType);

public sealed record GetAssetDocumentsQuery(long AssetId);

public sealed record GetAssetDocumentsResponse(
    long DocumentId,
    string FileName,
    string MimeType,
    long SizeBytes,
    string? Description,
    DateTime CreatedAt,
    string OwnerType,
    long OwnerId,
    string OwnerLabel);

public sealed record GetDocumentsByOwnerQuery(string OwnerType, long OwnerId);

public sealed record GetDocumentsByOwnerResponse(
    long DocumentId,
    string FileName,
    string MimeType,
    long SizeBytes,
    string? Description,
    DateTime CreatedAt,
    long? CreatedBy,
    int Version);

public sealed record UploadDocumentCommand(
    string OwnerType,
    long OwnerId,
    string? Description,
    IFormFile File);

public sealed record UploadDocumentResponse(
    long DocumentId,
    string OwnerType,
    long OwnerId,
    string FileName,
    string MimeType,
    long SizeBytes);
