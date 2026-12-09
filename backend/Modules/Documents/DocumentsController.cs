using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TecnmInventario.Api.Modules.Documents;

namespace TecnmInventario.Api.Modules.Documents;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class DocumentsController : ControllerBase
{
    private readonly DocumentsService _service;

    public DocumentsController(DocumentsService service)
    {
        _service = service;
    }

    // Límite de la petición: 5 MB + 64 KB de margen para el resto del formulario
    // (DocumentUploadLimits). Si lo supera: 413 (DocumentUploadSizeLimit, por
    // Content-Length) y [RequestSizeLimit] como defensa sin Content-Length. El
    // máximo del archivo (Storage:MaxFileSizeBytes) lo valida el validador (400).
    [HttpPost]
    [DocumentUploadSizeLimit]
    [RequestSizeLimit(DocumentUploadLimits.MaxRequestBodyBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = DocumentUploadLimits.MaxRequestBodyBytes)]
    public async Task<ActionResult<UploadDocumentResponse>> UploadDocument(
        [FromForm] UploadDocumentRequest request,
        CancellationToken cancellationToken)
    {
        var command = new UploadDocumentCommand(
            request.OwnerType, request.OwnerId, request.Description, request.File);

        var result = await _service.UploadDocumentAsync(command, cancellationToken);
        return CreatedAtAction(nameof(UploadDocument), new { result.DocumentId }, result);
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<GetDocumentsByOwnerResponse>>> GetDocumentsByOwner(
        [FromQuery] string ownerType,
        [FromQuery] long ownerId,
        CancellationToken cancellationToken)
    {
        var query = new GetDocumentsByOwnerQuery(ownerType, ownerId);
        var result = await _service.GetDocumentsByOwnerAsync(query, cancellationToken);
        return Ok(result);
    }

    // Todos los archivos del equipo; cada dueño se filtra por las reglas de documentos.
    [HttpGet("~/api/assets/{assetId:long}/documents")]
    [Authorize(Policy = "assets.view")]
    public async Task<ActionResult<IReadOnlyList<GetAssetDocumentsResponse>>> GetAssetDocuments(
        long assetId, CancellationToken cancellationToken)
        => Ok(await _service.GetAssetDocumentsAsync(new GetAssetDocumentsQuery(assetId), cancellationToken));

    [HttpGet("{documentId:long}/download")]
    public async Task<IActionResult> DownloadDocument(
        long documentId,
        CancellationToken cancellationToken)
    {
        var query = new DownloadDocumentQuery(documentId);
        var result = await _service.DownloadDocumentAsync(query, cancellationToken);
        return File(result.Content, result.MimeType, result.FileName);
    }

    [HttpDelete("{documentId:long}")]
    public async Task<ActionResult<DeleteDocumentResponse>> DeleteDocument(
        long documentId,
        [FromQuery] int expectedVersion,
        CancellationToken cancellationToken)
    {
        var command = new DeleteDocumentCommand(documentId, expectedVersion);
        var result = await _service.DeleteDocumentAsync(command, cancellationToken);
        return Ok(result);
    }
}
