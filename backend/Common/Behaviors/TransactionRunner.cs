using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Data;

namespace TecnmInventario.Api.Common.Behaviors;

/// <summary>Ejecuta una escritura de negocio dentro de una transacción.</summary>
public interface ITransactionRunner
{
    Task<T> RunAsync<T>(Func<Task<T>> work, CancellationToken cancellationToken, [CallerMemberName] string operation = "");

    Task RunAsync(Func<Task> work, CancellationToken cancellationToken, [CallerMemberName] string operation = "");
}

/// <summary>
/// Abre una transacción explícita alrededor de <c>work</c>. El commit no puede caer en el catch
/// de rollback: una vez confirmada la transacción, un fallo en un hook
/// post-commit se registra en log y no revierte ni relanza.
/// </summary>
public sealed class TransactionRunner(
    TecnmInventarioDbContext context,
    ITransactionScopeFactory transactionFactory,
    ITransactionHooks hooks,
    ILogger<TransactionRunner> logger) : ITransactionRunner
{
    public async Task RunAsync(Func<Task> work, CancellationToken cancellationToken, [CallerMemberName] string operation = "")
        => await RunAsync<object?>(async () => { await work(); return null; }, cancellationToken, operation);

    public async Task<T> RunAsync<T>(Func<Task<T>> work, CancellationToken cancellationToken, [CallerMemberName] string operation = "")
    {
        // Si el handler ya abrió una transacción, el dueño es él: no se anida
        // y tampoco se confirma ni revierte por su cuenta.
        if (transactionFactory.HasActiveTransaction)
        {
            return await work();
        }

        var strategy = context.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await transactionFactory.BeginAsync(cancellationToken);
            var committed = false;
            T response;

            try
            {
                response = await work();
                await transaction.CommitAsync(cancellationToken);
                committed = true;
            }
            catch
            {
                // Solo se compensa si el commit NO llegó a ocurrir.
                if (!committed)
                {
                    try
                    {
                        await transaction.RollbackAsync(CancellationToken.None);
                    }
                    catch (Exception rollbackException)
                    {
                        logger.LogError(rollbackException, "Falló el rollback de {MessageType}.", operation);
                    }

                    await RunRollbackHooksAsync(operation);
                }

                throw;
            }

            // Fuera del try de rollback: un fallo aquí ya no puede deshacer el
            // commit. Sus excepciones se capturan y se registran, sin relanzar.
            await RunCommitHooksAsync(operation);
            return response;
        });
    }

    private async Task RunCommitHooksAsync(string operation)
    {
        try
        {
            await hooks.RunCommitAsync();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Fallaron las acciones post-commit de {MessageType}.", operation);
        }
    }

    private async Task RunRollbackHooksAsync(string operation)
    {
        try
        {
            await hooks.RunRollbackAsync();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Fallaron las acciones de rollback de {MessageType}.", operation);
        }
    }
}
