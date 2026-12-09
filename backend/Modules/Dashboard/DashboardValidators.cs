using FluentValidation;

namespace TecnmInventario.Api.Modules.Dashboard;

public class GetDashboardHistoryValidator : AbstractValidator<GetDashboardHistoryQuery>
{
    public GetDashboardHistoryValidator()
    {
        RuleFor(x => x.Months).InclusiveBetween(1, 24).WithMessage("El periodo debe ser de 1 a 24 meses.");
    }
}
