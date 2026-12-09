using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Common.Audit;
using TecnmInventario.Api.Common.Behaviors;
using TecnmInventario.Api.Common.Deletion;
using TecnmInventario.Api.Common.Errors;
using TecnmInventario.Api.Common.Pagination;
using TecnmInventario.Api.Common.Security;
using TecnmInventario.Api.Core.Entities;
using TecnmInventario.Api.Data;

namespace TecnmInventario.Api.Modules.Suppliers;

public sealed class SuppliersService
{
    private readonly TecnmInventarioDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditLogService _auditLog;
    private readonly ISoftDeleteAuditor _softDeleteAuditor;
    private readonly IValidationRunner _validation;
    private readonly ITransactionRunner _transactions;

    public SuppliersService(
        TecnmInventarioDbContext context,
        ICurrentUserService currentUser,
        IAuditLogService auditLog,
        ISoftDeleteAuditor softDeleteAuditor,
        IValidationRunner validation,
        ITransactionRunner transactions)
    {
        _context = context;
        _currentUser = currentUser;
        _auditLog = auditLog;
        _softDeleteAuditor = softDeleteAuditor;
        _validation = validation;
        _transactions = transactions;
    }

    private static string? NullIfBlank(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    
    public async Task<CreateSupplierResponse> CreateSupplierAsync(
        CreateSupplierCommand command, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(command, cancellationToken);
        return await _transactions.RunAsync<CreateSupplierResponse>(async () =>
        {
            var now = DateTime.UtcNow;

            var supplier = new Supplier
            {
                Name = command.Name.Trim(),
                TaxId = NullIfBlank(command.TaxId),
                ContactName = NullIfBlank(command.ContactName),
                Email = NullIfBlank(command.Email),
                Phone = NullIfBlank(command.Phone),
                Address = NullIfBlank(command.Address),
                Notes = NullIfBlank(command.Notes),
                CreatedAt = now,
                UpdatedAt = now,
                CreatedBy = _currentUser.UserId,
                IsDeleted = false,
                Version = 1
            };

            _context.Suppliers.Add(supplier);
            await _context.SaveChangesAsync(cancellationToken);

            await _auditLog.LogAsync(
                tableName: "suppliers",
                recordId: supplier.SupplierId,
                action: "INSERT",
                oldData: null,
                newData: new
                {
                    supplier.Name,
                    supplier.TaxId,
                    supplier.ContactName,
                    supplier.Email,
                    supplier.Phone,
                    supplier.Address,
                    supplier.Notes,
                    supplier.Version
                },
                cancellationToken);

            return new CreateSupplierResponse(supplier.SupplierId, supplier.Name, supplier.Version);
    
        }, cancellationToken);
    }

    
    public async Task<DeleteSupplierResponse> DeleteSupplierAsync(
        DeleteSupplierCommand command, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(command, cancellationToken);
        var supplier = await _context.Suppliers
            .FirstOrDefaultAsync(s => s.SupplierId == command.SupplierId, cancellationToken);

        if (supplier is null)
        {
            throw new KeyNotFoundException("El proveedor solicitado no existe.");
        }

        // E1/E2: "en uso" incluye referencias en cualquier estado (también
        // borradas lógicamente), por eso IgnoreQueryFilters en cada comprobación.
        var hasAcquisitions = await _context.Acquisitions
            .IgnoreQueryFilters(["SoftDelete"])
            .AnyAsync(a => a.SupplierId == command.SupplierId, cancellationToken);
        if (hasAcquisitions)
        {
            throw new ReferenceInUseException(
                "No se puede eliminar el proveedor: tiene adquisiciones registradas.");
        }

        var hasWarranties = await _context.AssetWarranties
            .IgnoreQueryFilters(["SoftDelete"])
            .AnyAsync(w => w.SupplierId == command.SupplierId, cancellationToken);
        if (hasWarranties)
        {
            throw new ReferenceInUseException(
                "No se puede eliminar el proveedor: tiene garantías registradas.");
        }

        var hasLicenses = await _context.SoftwareLicenses
            .IgnoreQueryFilters(["SoftDelete"])
            .AnyAsync(l => l.SupplierId == command.SupplierId, cancellationToken);
        if (hasLicenses)
        {
            throw new ReferenceInUseException(
                "No se puede eliminar el proveedor: tiene licencias de software registradas.");
        }

        var beforeSnapshot = new
        {
            supplier.SupplierId,
            supplier.Name,
            supplier.TaxId,
            supplier.ContactName,
            supplier.Email,
            supplier.Phone,
            supplier.CreatedAt,
            supplier.CreatedBy,
            supplier.Version
        };

        await _softDeleteAuditor.DeleteAsync(
            supplier,
            recordId: supplier.SupplierId,
            expectedVersion: command.ExpectedVersion,
            tableName: "suppliers",
            snapshotBeforeDelete: beforeSnapshot,
            cancellationToken);

        return new DeleteSupplierResponse(supplier.SupplierId, true);
    
    }

    
    public async Task<PagedResult<GetSuppliersResponse>> GetSuppliersAsync(
        GetSuppliersQuery query, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(query, cancellationToken);
        // El clamping de PageSize (tope 100, mínimo 1) ya lo aplica el
        // PagedRequest usado por el controller; aquí solo se consume.
        var baseQuery = _context.Suppliers.OrderBy(s => s.Name);

        var totalCount = await baseQuery.CountAsync(cancellationToken);

        var items = await baseQuery
            .Skip((query.PageNumber - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(s => new GetSuppliersResponse(
                s.SupplierId, s.Name, s.TaxId, s.ContactName, s.Email, s.Phone, s.Address, s.Notes, s.Version))
            .ToListAsync(cancellationToken);

        return new PagedResult<GetSuppliersResponse>(items, query.PageNumber, query.PageSize, totalCount);
    
    }

    
    public async Task<UpdateSupplierResponse> UpdateSupplierAsync(
        UpdateSupplierCommand command, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(command, cancellationToken);
        return await _transactions.RunAsync<UpdateSupplierResponse>(async () =>
        {
            var supplier = await _context.Suppliers
                .FirstOrDefaultAsync(s => s.SupplierId == command.SupplierId, cancellationToken);

            if (supplier is null)
            {
                throw new KeyNotFoundException("El proveedor solicitado no existe.");
            }

            // Concurrencia optimista antes del atajo de "sin cambios": una versión
            // vieja siempre es 409, aunque los datos enviados sean idénticos.
            if (supplier.Version != command.ExpectedVersion)
            {
                throw new DbUpdateConcurrencyException(
                    "El proveedor fue modificado por otro usuario mientras tanto.");
            }

            var name = command.Name.Trim();
            var taxId = NullIfBlank(command.TaxId);
            var contactName = NullIfBlank(command.ContactName);
            var email = NullIfBlank(command.Email);
            var phone = NullIfBlank(command.Phone);
            var address = NullIfBlank(command.Address);
            var notes = NullIfBlank(command.Notes);

            // Un PUT idéntico no genera UPDATE, ni sube Version, ni se audita.
            var current = (
                supplier.Name,
                supplier.TaxId,
                supplier.ContactName,
                supplier.Email,
                supplier.Phone,
                supplier.Address,
                supplier.Notes);
            var requested = (name, taxId, contactName, email, phone, address, notes);
            if (current == requested)
            {
                return new UpdateSupplierResponse(supplier.SupplierId, supplier.Name, supplier.Version);
            }

            // Snapshot "antes" antes de mutar.
            var before = new
            {
                supplier.Name,
                supplier.TaxId,
                supplier.ContactName,
                supplier.Email,
                supplier.Phone,
                supplier.Address,
                supplier.Notes,
                supplier.Version
            };

            // Concurrencia optimista: comparamos contra la versión que el cliente
            // vio, no contra la que se acaba de leer.
            _context.Entry(supplier).Property(s => s.Version).OriginalValue = command.ExpectedVersion;

            supplier.Name = name;
            supplier.TaxId = taxId;
            supplier.ContactName = contactName;
            supplier.Email = email;
            supplier.Phone = phone;
            supplier.Address = address;
            supplier.Notes = notes;
            supplier.UpdatedBy = _currentUser.UserId;

            // UpdatedAt y Version los actualiza el trigger touch_version.
            await _context.SaveChangesAsync(cancellationToken);
            await _context.Entry(supplier).ReloadAsync(cancellationToken);

            var after = new
            {
                supplier.Name,
                supplier.TaxId,
                supplier.ContactName,
                supplier.Email,
                supplier.Phone,
                supplier.Address,
                supplier.Notes,
                supplier.Version
            };

            await _auditLog.LogAsync(
                tableName: "suppliers",
                recordId: supplier.SupplierId,
                action: "UPDATE",
                oldData: before,
                newData: after,
                cancellationToken);

            return new UpdateSupplierResponse(supplier.SupplierId, supplier.Name, supplier.Version);
    
        }, cancellationToken);
    }

}
