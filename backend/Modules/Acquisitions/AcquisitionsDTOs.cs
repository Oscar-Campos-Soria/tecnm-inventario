using TecnmInventario.Api.Common.Pagination;

namespace TecnmInventario.Api.Modules.Acquisitions;

public sealed record AcquisitionAssetInput(long AssetId, decimal? UnitCost);

public sealed record CreateAcquisitionCommand(
    long? SupplierId,
    string? PurchaseOrder,
    string? InvoiceNumber,
    DateOnly? AcquiredAt,
    decimal? Subtotal,
    decimal? TaxAmount,
    decimal? TotalAmount,
    string CurrencyCode,
    DateOnly? WarrantyStart,
    DateOnly? WarrantyEnd,
    string? Notes,
    IReadOnlyList<AcquisitionAssetInput> Assets);

public sealed record CreateAcquisitionResponse(long AcquisitionId, int AssetCount, int Version);

public sealed record DeleteAcquisitionCommand(long AcquisitionId, int ExpectedVersion);

public sealed record DeleteAcquisitionResponse(long AcquisitionId, bool Deleted);

public sealed record GetAcquisitionByIdQuery(long AcquisitionId);

public sealed record AcquisitionAssetLine(long AssetId, string InventoryCode, decimal? UnitCost);

public sealed record GetAcquisitionByIdResponse(
    long AcquisitionId,
    long? SupplierId,
    string? SupplierName,
    string? PurchaseOrder,
    string? InvoiceNumber,
    DateOnly? AcquiredAt,
    decimal? Subtotal,
    decimal? TaxAmount,
    decimal? TotalAmount,
    string CurrencyCode,
    DateOnly? WarrantyStart,
    DateOnly? WarrantyEnd,
    string? Notes,
    int Version,
    IReadOnlyList<AcquisitionAssetLine> Assets);

public sealed record GetAcquisitionsQuery(int PageNumber, int PageSize);

public sealed record GetAcquisitionsResponse(
    long AcquisitionId,
    long? SupplierId,
    string? SupplierName,
    string? PurchaseOrder,
    string? InvoiceNumber,
    DateOnly? AcquiredAt,
    decimal? TotalAmount,
    string CurrencyCode,
    int AssetCount,
    int Version);
