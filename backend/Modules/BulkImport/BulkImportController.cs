using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TecnmInventario.Api.Common.Errors;
using TecnmInventario.Api.Modules.BulkImport;

namespace TecnmInventario.Api.Modules.BulkImport;

[ApiController]
[Route("api/bulk-import/assets")]
[Authorize(Policy = "assets.create")]
public class BulkImportController : ControllerBase
{
    private readonly BulkImportService _service;

    public BulkImportController(BulkImportService service)
    {
        _service = service;
    }

    [HttpGet("template.xlsx")]
    public async Task<IActionResult> Template(CancellationToken cancellationToken)
    {
        var file = await _service.GetImportTemplateAsync(new GetImportTemplateQuery(), cancellationToken);
        return File(file.Content, file.ContentType, file.FileName);
    }

    [HttpPost("preview")]
    [RequestSizeLimit(ImportFile.MaxBytes + 64 * 1024)]
    public async Task<ActionResult<PreviewImportResponse>> Preview(IFormFile file, CancellationToken cancellationToken)
        => Ok(await _service.PreviewImportAsync(new PreviewImportQuery(await ReadAsync(file, cancellationToken)), cancellationToken));

    [HttpPost("commit")]
    [RequestSizeLimit(ImportFile.MaxBytes + 64 * 1024)]
    public async Task<ActionResult<CommitImportResponse>> Commit(IFormFile file, CancellationToken cancellationToken)
        => Ok(await _service.CommitImportAsync(new CommitImportCommand(await ReadAsync(file, cancellationToken)), cancellationToken));

    // ---- Conversión con IA: archivo "como venga" -> plantilla llena para revisar y subir arriba.

    [HttpGet("ai/status")]
    public async Task<ActionResult<GetAiStatusResponse>> AiStatus(CancellationToken cancellationToken)
        => Ok(await _service.GetAiStatusAsync(new GetAiStatusQuery(), cancellationToken));

    [HttpPost("ai/jobs")]
    [RequestSizeLimit(ImportFile.MaxBytes + 64 * 1024)]
    public async Task<ActionResult<StartAiConvertResponse>> StartAiConvert(IFormFile file, CancellationToken cancellationToken)
        => Accepted(await _service.StartAiConvertAsync(new StartAiConvertCommand(await ReadAsync(file, cancellationToken)), cancellationToken));

    [HttpGet("ai/jobs/{jobId:guid}")]
    public async Task<ActionResult<AiJobSnapshot>> AiJob(Guid jobId, CancellationToken cancellationToken)
        => Ok(await _service.GetAiJobAsync(new GetAiJobQuery(jobId), cancellationToken));

    [HttpGet("ai/jobs/{jobId:guid}/result.xlsx")]
    public async Task<IActionResult> AiJobResult(Guid jobId, CancellationToken cancellationToken)
    {
        var file = await _service.GetAiJobResultAsync(new GetAiJobResultQuery(jobId), cancellationToken);
        return File(file.Content, file.ContentType, file.FileName);
    }

    private static async Task<ImportFile> ReadAsync(IFormFile file, CancellationToken ct)
    {
        if (file.Length > ImportFile.MaxBytes)
            throw new BusinessRuleViolationException("El archivo pesa más de 5 MB.");
        using var stream = new MemoryStream();
        await file.CopyToAsync(stream, ct);
        return new ImportFile(file.FileName, stream.ToArray());
    }
}
