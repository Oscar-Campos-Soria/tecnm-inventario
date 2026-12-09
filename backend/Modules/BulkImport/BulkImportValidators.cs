using FluentValidation;
using TecnmInventario.Api.Modules.BulkImport;

namespace TecnmInventario.Api.Modules.BulkImport;

public class CommitImportValidator : AbstractValidator<CommitImportCommand>
{
    public CommitImportValidator()
    {
        RuleFor(x => x.File).SetValidator(new ImportFileValidator());
    }
}

public class PreviewImportValidator : AbstractValidator<PreviewImportQuery>
{
    public PreviewImportValidator()
    {
        RuleFor(x => x.File).SetValidator(new ImportFileValidator());
    }
}

public class ImportFileValidator : AbstractValidator<ImportFile>
{
    public ImportFileValidator()
    {
        RuleFor(f => f.Content).Must(c => c.Length > 0).WithMessage("El archivo está vacío.")
            .Must(c => c.Length <= ImportFile.MaxBytes).WithMessage("El archivo pesa más de 5 MB.");
        RuleFor(f => f.Extension).Must(e => e is ".xlsx" or ".csv").WithMessage("Sube un archivo .xlsx o .csv.");
    }
}

public class StartAiConvertValidator : AbstractValidator<StartAiConvertCommand>
{
    public StartAiConvertValidator()
    {
        RuleFor(x => x.File.Content).Must(c => c.Length > 0).WithMessage("El archivo está vacío.")
            .Must(c => c.Length <= ImportFile.MaxBytes).WithMessage("El archivo pesa más de 5 MB.");
        RuleFor(x => x.File.Extension).Must(e => SourceReader.Extensions.Contains(e))
            .WithMessage("Sube un archivo .xlsx, .csv, .pdf, .jpg o .png.");
    }
}
