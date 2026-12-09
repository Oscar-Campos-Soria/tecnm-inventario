using FluentValidation;
using FluentValidation.Results;
using ValidationException = TecnmInventario.Api.Common.Errors.ValidationException;

namespace TecnmInventario.Api.Common.Behaviors;

/// <summary>Valida un mensaje con todos sus <see cref="IValidator{T}"/> registrados.</summary>
public interface IValidationRunner
{
    Task ValidateAsync<T>(T message, CancellationToken cancellationToken);
}

public sealed class ValidationRunner(IServiceProvider serviceProvider) : IValidationRunner
{
    public async Task ValidateAsync<T>(T message, CancellationToken cancellationToken)
    {
        var validators = serviceProvider.GetServices<IValidator<T>>().ToList();
        if (validators.Count == 0)
        {
            return;
        }

        var context = new ValidationContext<T>(message);

        // En serie, no en paralelo: todos los validadores comparten el
        // DbContext scoped del request. Task.WhenAll lanzaba dos operaciones
        // simultáneas sobre el mismo contexto ("A second operation was started
        // on this context instance") en cuanto un validador consultaba la BD.
        // Se acumulan todos los fallos igual que antes.
        var failures = new List<ValidationFailure>();
        foreach (var validator in validators)
        {
            var result = await validator.ValidateAsync(context, cancellationToken);
            failures.AddRange(result.Errors.Where(failure => failure is not null));
        }

        if (failures.Count != 0)
        {
            throw new ValidationException(failures);
        }
    }
}
