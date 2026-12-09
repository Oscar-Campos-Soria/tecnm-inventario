using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using TecnmInventario.Api.Common.Behaviors;
using ValidationException = TecnmInventario.Api.Common.Errors.ValidationException;

namespace TecnmInventario.Api.Tests;

/// <summary>
/// 2.8: el ValidationRunner ejecuta los validadores en serie y acumula
/// todos los fallos en una sola ValidationException (mismo formato).
/// </summary>
public class ValidationRunnerTests
{
    private sealed record TestCommand(string Value);

    private static ValidationRunner Runner(params IValidator<TestCommand>[] validators)
    {
        var services = new ServiceCollection();
        foreach (var v in validators) services.AddSingleton(v);
        return new ValidationRunner(services.BuildServiceProvider());
    }

    private sealed class AlwaysFailsValidator : AbstractValidator<TestCommand>
    {
        public AlwaysFailsValidator(string property, string message)
        {
            RuleFor(_ => _.Value)
                .Must(_ => false)
                .WithMessage(message)
                .WithName(property);
        }
    }

    [Fact]
    public async Task Acumula_los_fallos_de_todos_los_validadores()
    {
        var runner = Runner(
            new AlwaysFailsValidator("Value", "primer fallo"),
                new AlwaysFailsValidator("Value", "segundo fallo"));

        var exception = await Assert.ThrowsAsync<ValidationException>(() => runner.ValidateAsync(new TestCommand("x"), CancellationToken.None));

        Assert.True(exception.Errors["Value"].Length >= 2);
        Assert.Contains("primer fallo", exception.Errors["Value"]);
        Assert.Contains("segundo fallo", exception.Errors["Value"]);
    }

    [Fact]
    public async Task Sin_fallos_no_lanza()
    {
        var runner = Runner();

        await runner.ValidateAsync(new TestCommand("x"), CancellationToken.None);
    }
}
