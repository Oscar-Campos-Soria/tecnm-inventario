using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Data;

namespace TecnmInventario.Api.Common.Persistence;

/// <summary>
/// Datos de la fila del activo leídos DESPUÉS de tomar el lock. Cualquier
/// decisión que dependa del estado del activo o de otras filas (por ejemplo,
/// contar incidentes abiertos) debe recalcularse con estos valores.
/// </summary>
public readonly record struct LockedAssetRow(
    long AssetId, long AssetStatusId, string AssetStatusCode, int Version);

/// <summary>
/// Bloquea la fila del activo con la función <c>lock_asset_row</c> (<c>SELECT ... FOR UPDATE</c>) dentro de la
/// transacción del llamador. Es el PRIMER lock de la transacción: serializa
/// las decisiones que dependen de otras filas (incidentes abiertos,
/// asignaciones vigentes) y evita que dos transacciones cuenten a la vez
/// estados que la otra todavía no ha confirmado.
/// </summary>
public static class AssetRowLock
{
    /// <summary>
    /// Toma el lock del activo sin leer la fila, para handlers que no cambian el activo pero
    /// dependen de su estado (no DADO_DE_BAJA) o serializan filas hijas por activo. Llamarlo
    /// ANTES de comprobar el estado: así una baja concurrente no se cuela entre ambos pasos.
    /// </summary>
    public static async Task LockForCheckAsync(
        TecnmInventarioDbContext context, long assetId, CancellationToken cancellationToken)
    {
        // InMemory (tests rápidos) no tiene bloqueos de fila; el caso real se prueba con Testcontainers.
        if (!context.Database.IsRelational())
        {
            return;
        }

        await context.LockAssetRow(assetId).AsNoTracking().FirstOrDefaultAsync(cancellationToken);
    }

    public static async Task<LockedAssetRow> LockAsync(
        TecnmInventarioDbContext context, long assetId, CancellationToken cancellationToken)
    {
        // Mismo guard que AssetStatusChanger: sin transacción del llamador, el
        // lock se liberaría al terminar la sentencia y no protegería nada.
        _ = context.Database.CurrentTransaction
            ?? throw new InvalidOperationException(
                "AssetRowLock requiere una transacción activa iniciada por el llamador.");

        // Función lock_asset_row (SELECT ... FOR UPDATE): el lock lo toma la transacción del llamador.
        var row = await context.LockAssetRow(assetId).AsNoTracking().FirstOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("El activo solicitado no existe.");

        return new LockedAssetRow(row.AssetId, row.AssetStatusId, row.AssetStatusCode, row.Version);
    }
}
