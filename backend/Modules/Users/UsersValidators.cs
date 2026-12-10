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

public class GetUserAccountsValidator : AbstractValidator<GetUserAccountsQuery>
{
    public GetUserAccountsValidator()
    {
        RuleFor(x => x.Search).MaximumLength(200).WithMessage("El texto de búsqueda es demasiado largo.");
    }
}

public class AssignUserRoleValidator : AbstractValidator<AssignUserRoleCommand>
{
    public AssignUserRoleValidator()
    {
        RuleFor(x => x.UserId).GreaterThan(0);
        RuleFor(x => x.ExpectedVersion)
            .GreaterThan(0).WithMessage("Debe indicar la versión de la cuenta que está viendo (expectedVersion).");
        RuleFor(x => x.Role)
            .Must(r => UsersService.AssignableRoles.Contains(r ?? ""))
            .WithMessage("Solo se puede asignar el rol TECNICO o USUARIO_GENERAL; ADMIN se define con ADMIN_EMAILS.");
    }
}
