using FluentValidation;

namespace TecnmInventario.Api.Modules.Users;

public class SearchDirectoryValidator : AbstractValidator<SearchDirectoryQuery>
{
    public SearchDirectoryValidator()
    {
        RuleFor(x => x.Q)
            .Must(q => (q ?? "").Trim().Length >= 3).WithMessage("Escribe al menos 3 caracteres para buscar.")
            .MaximumLength(200).WithMessage("El texto de búsqueda es demasiado largo.");
    }
}

public class ImportDirectoryUserValidator : AbstractValidator<ImportDirectoryUserCommand>
{
    public ImportDirectoryUserValidator()
    {
        RuleFor(x => x.CentralUserId).NotEmpty().WithMessage("La persona es obligatoria.");
    }
}
