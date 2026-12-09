using TecnmInventario.Api.Common.Pagination;

namespace TecnmInventario.Api.Modules.Suppliers;

public sealed record CreateSupplierCommand(
    string Name,
    string? TaxId,
    string? ContactName,
    string? Email,
    string? Phone,
    string? Address,
    string? Notes);

public sealed record CreateSupplierResponse(
    long SupplierId,
    string Name,
    int Version);

public sealed record DeleteSupplierCommand(long SupplierId, int ExpectedVersion);

public sealed record DeleteSupplierResponse(long SupplierId, bool Deleted);

public sealed record GetSuppliersQuery(int PageNumber, int PageSize);

public sealed record GetSuppliersResponse(
    long SupplierId,
    string Name,
    string? TaxId,
    string? ContactName,
    string? Email,
    string? Phone,
    // Necesarios para editar sin borrar dirección ni notas (UpdateSupplier reemplaza todo).
    string? Address,
    string? Notes,
    int Version);

public sealed record UpdateSupplierCommand(
    long SupplierId,
    int ExpectedVersion,
    string Name,
    string? TaxId,
    string? ContactName,
    string? Email,
    string? Phone,
    string? Address,
    string? Notes);

public sealed record UpdateSupplierResponse(long SupplierId, string Name, int Version);
