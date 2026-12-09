using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TecnmInventario.Api.Common.Audit;
using TecnmInventario.Api.Common.Behaviors;
using TecnmInventario.Api.Common.Deletion;
using TecnmInventario.Api.Common.Errors;
using TecnmInventario.Api.Common.Storage;
using TecnmInventario.Api.Core.Entities;
using TecnmInventario.Api.Data;

namespace TecnmInventario.Api.Modules.Documents;

public sealed class DocumentsService
{
    private readonly TecnmInventarioDbContext _context;
    private readonly IDocumentAccessAuthorizer _accessAuthorizer;
    private readonly ISoftDeleteAuditor _softDeleteAuditor;
    private readonly IFileStorageService _fileStorage;
    private readonly ILogger<DocumentsService> _logger;
    private readonly Common.Security.ICurrentUserService _currentUser;
    private readonly ITransactionHooks _hooks;
    private readonly IAuditLogService _auditLog;
    private readonly IValidationRunner _validation;
    private readonly ITransactionRunner _transactions;

    public DocumentsService(
        TecnmInventarioDbContext context,
        IDocumentAccessAuthorizer accessAuthorizer,
        ISoftDeleteAuditor softDeleteAuditor,
        IFileStorageService fileStorage,
        ILogger<DocumentsService> logger,
        Common.Security.ICurrentUserService currentUser,
        ITransactionHooks hooks,
        IAuditLogService auditLog,
        IValidationRunner validation,
        ITransactionRunner transactions)
    {
        _context = context;
        _accessAuthorizer = accessAuthorizer;
        _softDeleteAuditor = softDeleteAuditor;
        _fileStorage = fileStorage;
        _logger = logger;
        _currentUser = currentUser;
        _hooks = hooks;
        _auditLog = auditLog;
        _validation = validation;
        _transactions = transactions;
    }

    private async Task<bool> CanReadAsync(string ownerType, long ownerId, CancellationToken cancellationToken)
    {
        try
        {
            await _accessAuthorizer.EnsureAuthorizedAsync(ownerType, ownerId, DocumentOperation.Read, null, cancellationToken);
            return true;
        }
        catch (Exception ex) when (ex is ForbiddenAccessException or KeyNotFoundException)
        {
            return false;
        }
    }

    // Resolución del dueño por OwnerType (los mismos 4 tipos que el CHECK de
    // documents.owner_type y que el trigger trg_documents_validate_owner de la
    // BD, que solo comprueba EXISTENCIA, no el borrado lógico).
    // AssetDisposal no tiene is_deleted: una baja formal no se borra.
    // R3c (regla 20): un incidente o un mantenimiento cuyo ACTIVO está borrado
    // lógicamente tampoco admite documentos. Acquisition no tiene un activo
    // directo (relación N:M en acquisition_assets) y AssetDisposal sí, pero su
    // regla con el borrado del activo está pendiente del módulo AssetDisposal.
    private async Task EnsureOwnerExistsAsync(string ownerType, long ownerId, CancellationToken cancellationToken)
    {
        var exists = ownerType switch
        {
            DocumentOwnerTypes.Incident => await _context.Incidents
                .AnyAsync(i => i.IncidentId == ownerId && !i.IsDeleted
                    && _context.Assets.Any(a => a.AssetId == i.AssetId && !a.IsDeleted), cancellationToken),
            DocumentOwnerTypes.Maintenance => await _context.MaintenanceRecords
                .AnyAsync(m => m.MaintenanceRecordId == ownerId && !m.IsDeleted
                    && _context.Assets.Any(a => a.AssetId == m.AssetId && !a.IsDeleted), cancellationToken),
            DocumentOwnerTypes.AssetDisposal => await _context.AssetDisposals
                .AnyAsync(d => d.AssetDisposalId == ownerId, cancellationToken),
            DocumentOwnerTypes.Acquisition => await _context.Acquisitions
                .AnyAsync(a => a.AcquisitionId == ownerId && !a.IsDeleted, cancellationToken),
            // El autorizador ya comprobó que el ticket existe y que es del solicitante.
            DocumentOwnerTypes.Ticket => await _context.Tickets
                .AnyAsync(t => t.TicketId == ownerId, cancellationToken),
            _ => false
        };

        if (!exists)
        {
            throw new BusinessRuleViolationException(
                "El elemento al que se quiere adjuntar el documento no existe o fue eliminado.");
        }
    }

    
    public async Task<DeleteDocumentResponse> DeleteDocumentAsync(
        DeleteDocumentCommand command, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(command, cancellationToken);
        var document = await _context.Documents
            .FirstOrDefaultAsync(d => d.DocumentId == command.DocumentId, cancellationToken);

        if (document is null)
        {
            throw new KeyNotFoundException("El documento solicitado no existe.");
        }

        await _accessAuthorizer.EnsureAuthorizedAsync(
            document.OwnerType, document.OwnerId, DocumentOperation.Delete, document.CreatedBy, cancellationToken);

        // Snapshot ANTES de borrar: la auditoría debe conservar exactamente
        // qué se eliminó (quién lo subió, cuándo, con qué se relacionaba).
        var beforeSnapshot = new
        {
            document.DocumentId,
            document.OwnerType,
            document.OwnerId,
            document.FileName,
            document.MimeType,
            document.SizeBytes,
            document.Description,
            document.CreatedAt,
            document.CreatedBy,
            document.Version
        };

        await _softDeleteAuditor.DeleteAsync(
            document,
            recordId: document.DocumentId,
            expectedVersion: command.ExpectedVersion,
            tableName: "documents",
            snapshotBeforeDelete: beforeSnapshot,
            cancellationToken);

        return new DeleteDocumentResponse(document.DocumentId, true);
    
    }

    
    public async Task<DownloadDocumentResult> DownloadDocumentAsync(
        DownloadDocumentQuery query, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(query, cancellationToken);
        var document = await _context.Documents
            .FirstOrDefaultAsync(d => d.DocumentId == query.DocumentId && !d.IsDeleted, cancellationToken);

        if (document is null)
        {
            throw new KeyNotFoundException("El documento solicitado no existe.");
        }

        await _accessAuthorizer.EnsureAuthorizedAsync(
            document.OwnerType, document.OwnerId, DocumentOperation.Read, document.CreatedBy, cancellationToken);

        // ST2: registro existente pero archivo físico ausente, o clave que no
        // resuelve dentro de la raíz (traversal, enlace simbólico): 404 con
        // mensaje fijo. El log lleva el document_id y el tipo de fallo, NUNCA
        // rutas absolutas ni la clave de almacenamiento.
        Stream stream;
        try
        {
            stream = await _fileStorage.OpenReadAsync(document.StorageKey, cancellationToken);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException or StoragePathException)
        {
            _logger.LogError(
                "Descarga imposible para el documento {DocumentId}: {Reason}",
                document.DocumentId, ex.GetType().Name);
            throw new KeyNotFoundException("El archivo no está disponible.");
        }

        // R3b: el nombre de Content-Disposition pasa SIEMPRE por la misma
        // sanitización que en la subida, también para documentos antiguos cuyo
        // file_name se guardó crudo (con separadores o ".."). La extensión de
        // respaldo sale de la clave de almacenamiento (GUID + extensión).
        var downloadName = DocumentFileNames.Sanitize(document.FileName, Path.GetExtension(document.StorageKey));

        return new DownloadDocumentResult(stream, downloadName, document.MimeType);
    
    }

    
    public async Task<IReadOnlyList<GetAssetDocumentsResponse>> GetAssetDocumentsAsync(
        GetAssetDocumentsQuery query, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(query, cancellationToken);
        var assetId = query.AssetId;
        if (!await _context.Assets.AnyAsync(a => a.AssetId == assetId && !a.IsDeleted, cancellationToken))
            throw new KeyNotFoundException("El activo solicitado no existe.");

        // Dueños del activo con su etiqueta legible. Por equipo son pocas filas.
        var owners = new Dictionary<(string Type, long Id), string>();
        foreach (var i in await _context.Incidents.AsNoTracking().Where(i => i.AssetId == assetId)
                     .Select(i => new { i.IncidentId, i.Title }).ToListAsync(cancellationToken))
            owners[(DocumentOwnerTypes.Incident, i.IncidentId)] = $"Incidente #{i.IncidentId}: {i.Title}";
        foreach (var m in await _context.MaintenanceRecords.AsNoTracking().Where(m => m.AssetId == assetId)
                     .Select(m => new { m.MaintenanceRecordId, Type = m.MaintenanceType.Name }).ToListAsync(cancellationToken))
            owners[(DocumentOwnerTypes.Maintenance, m.MaintenanceRecordId)] = $"{m.Type} #{m.MaintenanceRecordId}";
        foreach (var d in await _context.AssetDisposals.AsNoTracking().Where(d => d.AssetId == assetId)
                     .Select(d => new { d.AssetDisposalId, d.Folio }).ToListAsync(cancellationToken))
            owners[(DocumentOwnerTypes.AssetDisposal, d.AssetDisposalId)] = $"Baja {d.Folio}";
        foreach (var a in await _context.AcquisitionAssets.AsNoTracking().Where(x => x.AssetId == assetId)
                     .Join(_context.Acquisitions, x => x.AcquisitionId, a => a.AcquisitionId,
                         (x, a) => new { a.AcquisitionId, a.PurchaseOrder })
                     .ToListAsync(cancellationToken))
            owners[(DocumentOwnerTypes.Acquisition, a.AcquisitionId)] =
                a.PurchaseOrder is null ? $"Compra #{a.AcquisitionId}" : $"Compra OC {a.PurchaseOrder}";
        foreach (var t in await _context.Tickets.AsNoTracking().Where(t => t.AssetId == assetId)
                     .Select(t => new { t.TicketId, t.Title }).ToListAsync(cancellationToken))
            owners[(DocumentOwnerTypes.Ticket, t.TicketId)] = $"Ticket #{t.TicketId}: {t.Title}";

        if (owners.Count == 0)
            return Array.Empty<GetAssetDocumentsResponse>();

        var ownerIds = owners.Keys.Select(k => k.Id).Distinct().ToList();
        var candidates = await _context.Documents.AsNoTracking()
            .Where(d => !d.IsDeleted && ownerIds.Contains(d.OwnerId))
            .OrderByDescending(d => d.CreatedAt)
            .ToListAsync(cancellationToken);

        var allowed = new Dictionary<(string, long), bool>();
        var result = new List<GetAssetDocumentsResponse>();
        foreach (var d in candidates)
        {
            var key = (d.OwnerType, d.OwnerId);
            if (!owners.TryGetValue(key, out var label))
                continue; // mismo id, otro tipo de dueño

            if (!allowed.TryGetValue(key, out var canRead))
                allowed[key] = canRead = await CanReadAsync(d.OwnerType, d.OwnerId, cancellationToken);
            if (!canRead)
                continue;

            result.Add(new GetAssetDocumentsResponse(
                d.DocumentId, d.FileName, d.MimeType, d.SizeBytes, d.Description, d.CreatedAt,
                d.OwnerType, d.OwnerId, label));
        }

        return result;
    
    }

    
    public async Task<IReadOnlyList<GetDocumentsByOwnerResponse>> GetDocumentsByOwnerAsync(
        GetDocumentsByOwnerQuery query, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(query, cancellationToken);
        await _accessAuthorizer.EnsureAuthorizedAsync(
            query.OwnerType, query.OwnerId, DocumentOperation.Read, null, cancellationToken);

        return await _context.Documents
            .Where(d => !d.IsDeleted
                && d.OwnerType == query.OwnerType
                && d.OwnerId == query.OwnerId)
            .OrderByDescending(d => d.CreatedAt)
            .Select(d => new GetDocumentsByOwnerResponse(
                d.DocumentId,
                d.FileName,
                d.MimeType,
                d.SizeBytes,
                d.Description,
                d.CreatedAt,
                d.CreatedBy,
                d.Version))
            .ToListAsync(cancellationToken);
    
    }

    
    public async Task<UploadDocumentResponse> UploadDocumentAsync(
        UploadDocumentCommand command, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(command, cancellationToken);
        return await _transactions.RunAsync<UploadDocumentResponse>(async () =>
        {
            await _accessAuthorizer.EnsureAuthorizedAsync(
                command.OwnerType, command.OwnerId, DocumentOperation.Upload, null, cancellationToken);

            // ST5: el dueño debe existir y no estar borrado lógicamente. Va ANTES de
            // escribir el archivo: así un dueño inválido no deja nada en disco.
            await EnsureOwnerExistsAsync(command.OwnerType, command.OwnerId, cancellationToken);

            // ST4: el tipo sale del contenido. El validador ya lo comprobó; se repite
            // aquí porque el handler no debe fiarse de haberse invocado tras él.
            var fileType = DocumentFileTypes.Detect(command.File)
                ?? throw new BusinessRuleViolationException(
                    $"Tipo de archivo no permitido. Formatos aceptados: {DocumentFileTypes.AcceptedFormatsDescription}.");

            // Nombre en disco: GUID + extensión del tipo DETECTADO.
            string storageKey;
            await using (var stream = command.File.OpenReadStream())
            {
                storageKey = await _fileStorage.SaveAsync(stream, fileType.Extension, cancellationToken);
            }

            // El archivo físico ya existe fuera de la base de datos: si la
            // transacción del comando no se confirma (fallo del SaveChanges o de
            // audit_log), se borra para no dejar huérfanos. El hook solo se
            // ejecuta cuando TransactionRunner es el dueño de la transacción.
            _hooks.OnRollback(() => _fileStorage.DeleteAsync(storageKey, CancellationToken.None));

            var now = DateTime.UtcNow;
            var document = new Document
            {
                OwnerType = command.OwnerType,
                OwnerId = command.OwnerId,
                // El nombre del cliente es solo un dato (sin separadores ni controles).
                FileName = DocumentFileNames.Sanitize(command.File.FileName, fileType.Extension),
                StorageKey = storageKey,
                MimeType = fileType.MimeType,
                SizeBytes = command.File.Length,
                Description = command.Description,
                CreatedAt = now,
                UpdatedAt = now,
                CreatedBy = _currentUser.UserId,
                IsDeleted = false,
                Version = 1
            };

            _context.Documents.Add(document);

            try
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch
            {
                // Red de seguridad si el handler se ejecuta sin el behavior (por
                // ejemplo, invocado directamente): DeleteAsync es idempotente.
                await _fileStorage.DeleteAsync(storageKey, CancellationToken.None);
                throw;
            }

            // StorageKey es una clave relativa (Guid + extensión), no una ruta
            // absoluta del servidor: se incluye en el snapshot sin exponer rutas.
            await _auditLog.LogAsync(
                tableName: "documents",
                recordId: document.DocumentId,
                action: "INSERT",
                oldData: null,
                newData: new
                {
                    document.OwnerType,
                    document.OwnerId,
                    document.FileName,
                    document.StorageKey,
                    document.MimeType,
                    document.SizeBytes,
                    document.Description,
                    document.Version
                },
                cancellationToken);

            return new UploadDocumentResponse(
                document.DocumentId, document.OwnerType, document.OwnerId,
                document.FileName, document.MimeType, document.SizeBytes);
    
        }, cancellationToken);
    }

}
