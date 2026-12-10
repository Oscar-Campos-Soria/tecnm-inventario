using System.Text.RegularExpressions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TecnmInventario.Api.Common.Behaviors;
using TecnmInventario.Api.Common.Security;
using TecnmInventario.Api.Data;
using TecnmInventario.Api.Modules.Users;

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

    // Orden validación → transacción (antes lo garantizaba el pipeline de Mediator; ahora cada service).
    // Regla 13: cada método público de un service empieza con IValidationRunner.ValidateAsync.
    [Fact]
    public void Cada_metodo_publico_de_un_service_valida_antes_de_todo()
    {
        var backend = new DirectoryInfo(AppContext.BaseDirectory);
        while (backend is not null && !File.Exists(Path.Combine(backend.FullName, "TecnmInventario.Api.csproj")))
            backend = backend.Parent;
        Assert.NotNull(backend);

        var signature = new Regex(@"\n\s*public (?:async )?(?:Task|ValueTask)(?:<.*?>)? (\w+)\((?:.*?)\)\s*\{", RegexOptions.Singleline);
        var methods = 0;
        var offenders = new List<string>();
        foreach (var file in Directory.GetFiles(Path.Combine(backend.FullName, "Modules"), "*Service.cs", SearchOption.AllDirectories))
        {
            var source = File.ReadAllText(file);
            foreach (Match m in signature.Matches(source))
            {
                methods++;
                var first = source[m.Index..].Split('{', 2)[1].Split('\n')
                    .Select(l => l.Trim()).First(l => l.Length > 0 && !l.StartsWith("//", StringComparison.Ordinal));
                if (!first.StartsWith("await _validation.ValidateAsync(", StringComparison.Ordinal))
                    offenders.Add($"{Path.GetFileName(file)}: {m.Groups[1].Value} empieza con «{first}»");
            }
        }

        Assert.True(methods > 100, $"Solo se encontraron {methods} métodos: ¿cambió la estructura de Modules/?");
        Assert.Empty(offenders);
    }

    private sealed class SpyTransactionRunner : ITransactionRunner
    {
        public int Calls { get; private set; }

        public Task<T> RunAsync<T>(Func<Task<T>> work, CancellationToken cancellationToken, string operation = "")
        {
            Calls++;
            return work();
        }

        public Task RunAsync(Func<Task> work, CancellationToken cancellationToken, string operation = "")
        {
            Calls++;
            return work();
        }
    }

    [Fact]
    public async Task Un_comando_invalido_no_abre_transaccion()
    {
        var validation = new ValidationRunner(new ServiceCollection()
            .AddSingleton<IValidator<AssignUserRoleCommand>, AssignUserRoleValidator>().BuildServiceProvider());
        var transactions = new SpyTransactionRunner();
        var service = new UsersService(TestDb.Create(), null!, validation, transactions, null!, null!,
            Options.Create(new AuthOptions()), NullLogger<UsersService>.Instance, new FakeCurrentUser(), null!, null!);

        await Assert.ThrowsAsync<TecnmInventario.Api.Common.Errors.ValidationException>(() =>
            service.AssignUserRoleAsync(new AssignUserRoleCommand(5, "ADMIN", 1), CancellationToken.None));

        Assert.Equal(0, transactions.Calls);
    }
}
