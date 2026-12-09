using TecnmInventario.Api.Common.Pagination;
using TecnmInventario.Api.Common.Pdf;

namespace TecnmInventario.Api.Modules.Disposals;

public sealed record CreateDisposalCommand(
    long AssetId,
    // Versión del activo que el usuario vio (concurrencia optimista sobre assets).
    int ExpectedVersion,
    long DisposalReasonId,
    string Folio,
    string? Dictamen,
    DateOnly? DisposedAt);

public sealed record CreateDisposalResponse(
    long AssetDisposalId,
    long AssetId,
    string Folio,
    DateOnly DisposedAt,
    string AssetStatusCode,
    int AssetVersion);

public sealed record GetDisposalActQuery(long AssetDisposalId);

public sealed record GetDisposalsQuery(
    int PageNumber,
    int PageSize,
    long? AssetId,
    long? DisposalReasonId,
    string? Search);

public sealed record GetDisposalsResponse(
    long AssetDisposalId,
    long AssetId,
    string AssetInventoryCode,
    string AssetTypeName,
    string ReasonCode,
    string ReasonName,
    string Folio,
    string? Dictamen,
    DateOnly DisposedAt,
    string? CreatedByUsername,
    DateTime CreatedAt);
