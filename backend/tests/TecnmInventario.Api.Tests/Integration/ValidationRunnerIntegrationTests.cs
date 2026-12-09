using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Common.Behaviors;
using TecnmInventario.Api.Data;

namespace TecnmInventario.Api.Tests.Integration;

/// <summary>
/// 2.8: el ValidationRunner debe ejecutar los validadores en serie. Varios
/// validadores comparten el DbContext scoped del request; si se lanzan en
/// paralelo, EF Core detecta "A second operation was started on this context
/// instance" en cuanto una consulta sigue en vuelo cuando empieza la otra.
/// </summary>
[Trait("Category", "Integration")]
public sealed class ValidationRunnerIntegrationTests : PostgresTestBase
{
    private sealed record ProbeCommand(string Value);

    /// <summary>
    /// Se apoya en <c>pg_sleep</c> para que la primera operación siga en vuelo
    /// cuando arranca la segunda. Con InMemory las consultas terminan de forma
    /// síncrona y el detector de concurrencia de EF nunca llega a dispararse.
    /// </summary>
    private sealed class SlowDbValidator : AbstractValidator<ProbeCommand>
    {
        public SlowDbValidator(TecnmInventarioDbContext context)
        {
            RuleFor(x => x.Value).MustAsync(async (_, cancellationToken) =>
            {
                await context.Database.ExecuteSqlRawAsync("select pg_sleep(0.05)", cancellationToken);
                return true;
            });
        }
    }

    public ValidationRunnerIntegrationTests(PostgresContainerFixture fixture)
        : base(fixture)
    {
    }

    [DockerFact]
    public async Task Validadores_que_comparten_el_DbContext_se_ejecutan_sin_solaparse()
    {
        await using var db = await CreateDatabaseAsync();
        using var context = db.CreateContext();

        var services = new ServiceCollection();
        services.AddSingleton<IValidator<ProbeCommand>>(new SlowDbValidator(context));
        services.AddSingleton<IValidator<ProbeCommand>>(new SlowDbValidator(context));
        var runner = new ValidationRunner(services.BuildServiceProvider());

        // No debe lanzar "A second operation was started on this context instance".
        await runner.ValidateAsync(new ProbeCommand("x"), CancellationToken.None);
    }
}
