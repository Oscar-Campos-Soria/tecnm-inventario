using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TecnmInventario.Api.Common.Behaviors;
using TecnmInventario.Api.Data;

namespace TecnmInventario.Api.Tests;

public class PipelineRegistrationTests
{
    private static ServiceCollection Build()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<TecnmInventarioDbContext>(options =>
            options.UseInMemoryDatabase($"pipeline-{Guid.NewGuid()}"));
        services.AddBusinessPipeline();
        return services;
    }

    [Theory]
    [InlineData(typeof(IValidationRunner))]
    [InlineData(typeof(ITransactionRunner))]
    [InlineData(typeof(ITransactionHooks))]
    [InlineData(typeof(ITransactionScopeFactory))]
    public void Los_servicios_del_pipeline_quedan_registrados_como_scoped(Type service)
    {
        var descriptor = Build().Single(d => d.ServiceType == service);

        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
    }

    [Fact]
    public void Los_runners_se_resuelven_desde_un_scope()
    {
        using var provider = Build().BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();

        Assert.IsType<ValidationRunner>(scope.ServiceProvider.GetRequiredService<IValidationRunner>());
        Assert.IsType<TransactionRunner>(scope.ServiceProvider.GetRequiredService<ITransactionRunner>());
    }
}
