using Mediator;
using Microsoft.Extensions.Options;
using TecnmInventario.Api.Common.Security;

namespace TecnmInventario.Api.Features.Auth.GetProviders;

public sealed class GetProvidersHandler : IQueryHandler<GetProvidersQuery, GetProvidersResponse>
{
    private readonly AuthOptions _options;
    private readonly IHostEnvironment _environment;

    public GetProvidersHandler(IOptions<AuthOptions> options, IHostEnvironment environment)
    {
        _options = options.Value;
        _environment = environment;
    }

    public ValueTask<GetProvidersResponse> Handle(GetProvidersQuery query, CancellationToken cancellationToken)
    {
        var central = _options.LoginControl;
        // Solo el simulador (Development + DevStub; el validador de arranque lo impide en cualquier otro entorno).
        var dev = _environment.IsDevelopment() && central.DevStub
            ? new List<DevLogin>
            {
                new("Administrador (prueba)", central.DevAdminEmail),
                new("Usuario general (prueba)", central.DevUserEmail),
            }.Where(d => d.Email.Length > 0).ToList()
            : null;

        return ValueTask.FromResult(new GetProvidersResponse(central.IsConfigured ? central.BaseUrl : null, dev));
    }
}
