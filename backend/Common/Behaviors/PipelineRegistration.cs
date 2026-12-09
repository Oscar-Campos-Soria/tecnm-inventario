namespace TecnmInventario.Api.Common.Behaviors;

/// <summary>
/// Registro del pipeline de negocio: runners de validación y transacción, hooks y fábrica de scope.
/// </summary>
public static class PipelineRegistration
{
    public static IServiceCollection AddBusinessPipeline(this IServiceCollection services)
    {
        services.AddScoped<ITransactionHooks, TransactionHooks>();
        services.AddScoped<ITransactionScopeFactory, DbContextTransactionScopeFactory>();
        services.AddScoped<IValidationRunner, ValidationRunner>();
        services.AddScoped<ITransactionRunner, TransactionRunner>();
        return services;
    }
}
