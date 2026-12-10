namespace TecnmCli.Tui;

/// <summary>
/// Una operación del menú que se puede cancelar con Ctrl+C sin cerrar tecnm. El programa externo en curso (docker) recibe el
/// mismo Ctrl+C y termina con error, así que la operación sigue su camino de falla normal (revierte, vuelve a encender la API);
/// Token corta las esperas y los puntos donde todavía no se ha tocado nada. Un segundo Ctrl+C sí cierra.
/// </summary>
internal sealed class OperationScope : IDisposable
{
    private static OperationScope? _current;
    private readonly CancellationTokenSource _cancel = new();

    /// <summary>Fuera del menú (modo directo) no hay operación: Ctrl+C termina el proceso, como siempre.</summary>
    public static CancellationToken Token => _current?._cancel.Token ?? CancellationToken.None;

    public OperationScope()
    {
        _current = this;
        Console.CancelKeyPress += OnCancel;
    }

    public bool Cancelled => _cancel.IsCancellationRequested;

    private void OnCancel(object? sender, ConsoleCancelEventArgs e)
    {
        if (Cancelled) return;
        e.Cancel = true;
        _cancel.Cancel();
    }

    public void Dispose()
    {
        Console.CancelKeyPress -= OnCancel;
        _current = null;
        _cancel.Dispose();
    }
}
