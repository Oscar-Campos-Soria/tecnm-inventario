using Spectre.Console;

namespace TecnmCli.Tui;

/// <summary>
/// Pantalla completa mientras una vista está abierta. Solo escribe las líneas que cambiaron (por eso no parpadea)
/// y todo lo dibuja el mismo hilo que lee el teclado (por eso no hay carreras).
/// </summary>
internal sealed class Terminal : IDisposable
{
    private static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(15);
    private (int Width, int Height) _size;
    private List<Span[]> _shown = [];

    public Terminal()
    {
        Console.CursorVisible = false;
        // Ctrl+C puede terminar el proceso sin pasar por Dispose: el cursor no debe quedarse oculto.
        Console.CancelKeyPress += ShowCursor;
    }

    public void Dispose()
    {
        Console.CancelKeyPress -= ShowCursor;
        Console.Clear();
        Console.CursorVisible = true;
    }

    private static void ShowCursor(object? sender, ConsoleCancelEventArgs e) => Console.CursorVisible = true;

    public static (int Width, int Height) Size
    {
        get
        {
            try { return Console.WindowWidth > 0 ? (Console.WindowWidth, Console.WindowHeight) : (80, 24); }
            catch (IOException) { return (80, 24); }
        }
    }

    public void Draw(Func<int, int, List<Span[]>> compose)
    {
        try
        {
            if (Size != _size)
            {
                _size = Size;
                Console.Clear();
                _shown = [];
            }
            var frame = compose(_size.Width, _size.Height);
            for (var row = 0; row < Math.Max(frame.Count, _shown.Count); row++)
            {
                var line = row < frame.Count ? frame[row] : [];
                if (row < _shown.Count && _shown[row].SequenceEqual(line)) continue;
                Console.SetCursorPosition(0, row);
                Write([.. line, new Span(new string(' ', Math.Max(_size.Width - 1 - Lines.Length(line), 0)))]);
            }
            _shown = frame;
        }
        // La ventana se encogió a medio dibujar: se repite completo en la siguiente vuelta.
        catch (Exception ex) when (ex is ArgumentOutOfRangeException or IOException) { _size = default; }
    }

    public static void Write(Span[] line)
    {
        var text = new Paragraph();
        foreach (var span in line) text.Append(span.Text, Theme.Style(span.Tone));
        AnsiConsole.Write(text);
    }

    /// <summary>La siguiente tecla, o null si pasó el tiempo o cambió el tamaño (hay que volver a dibujar).</summary>
    public async Task<ConsoleKeyInfo?> KeyAsync(TimeSpan wait)
    {
        for (var waited = TimeSpan.Zero; !Console.KeyAvailable; waited += Poll)
        {
            if (waited >= wait || Size != _size) return null;
            await Task.Delay(Poll, OperationScope.Token);
        }
        return Console.ReadKey(intercept: true);
    }

    /// <summary>Espera una tecla fuera de una vista. Ctrl+C durante una operación la cancela en vez de quedarse esperando.</summary>
    public static ConsoleKeyInfo ReadKey()
    {
        while (!Console.KeyAvailable) Task.Delay(Poll, OperationScope.Token).GetAwaiter().GetResult();
        return Console.ReadKey(intercept: true);
    }
}
