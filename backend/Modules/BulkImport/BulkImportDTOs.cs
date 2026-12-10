using TecnmInventario.Api.Common.Behaviors;
using TecnmInventario.Api.Common.Pdf;
using TecnmInventario.Api.Modules.BulkImport;

namespace TecnmInventario.Api.Modules.BulkImport;

public sealed record CommitImportCommand(ImportFile File);

public sealed record CommitImportResponse(int Created, IReadOnlyList<long> AssetIds);

/// <summary>Plantilla llena por la IA (solo del usuario que inició la conversión).</summary>
public sealed record GetAiJobResultQuery(Guid JobId);

/// <summary>Estado de una conversión con IA (solo del usuario que la inició).</summary>
public sealed record GetAiJobQuery(Guid JobId);

/// <summary>¿El asistente IA está encendido? La pantalla oculta la conversión si no.</summary>
public sealed record GetAiStatusQuery;

public sealed record GetAiStatusResponse(bool Enabled);

public sealed record GetImportTemplateQuery;

public sealed record PreviewImportQuery(ImportFile File);

public sealed record PreviewRow(int RowNumber, string? InventoryCode, string? TypeName, string? LocationName, IReadOnlyList<string> Errors,
    string? NewManufacturer, string? NewModel);

public sealed record PreviewImportResponse(int TotalRows, int ValidRows, IReadOnlyList<PreviewRow> Rows);

/// <summary>Archivo subido (el controller lo lee una vez a memoria; máximo 5 MB).</summary>
public sealed record ImportFile(string FileName, byte[] Content)
{
    public const int MaxBytes = 5 * 1024 * 1024;
    public const int MaxRows = 1000;

    public string Extension => Path.GetExtension(FileName).ToLowerInvariant();
}

/// <summary>Forma un archivo para que la IA lo convierta a la plantilla. No escribe en la BD.</summary>
public sealed record StartAiConvertCommand(ImportFile File);

public sealed record StartAiConvertResponse(Guid JobId);
