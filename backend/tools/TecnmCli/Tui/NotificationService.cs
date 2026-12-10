using System.Globalization;

namespace TecnmCli.Tui;

/// <summary>Avisos durante una operación y su resultado al terminar.</summary>
internal static class NotificationService
{
    /// <summary>Una línea con icono. El texto va sin partir (lo acomoda la terminal): así una ruta o un comando se copian completos.</summary>
    public static void Message(string icon, Tone tone, string text)
    {
        Terminal.Write([new Span($"{icon} ", tone)]);
        Console.WriteLine(text);
    }

    public static void Result(string operation, bool ok, bool cancelled, TimeSpan elapsed, string? error)
    {
        var time = elapsed.TotalSeconds < 60
            ? string.Create(CultureInfo.InvariantCulture, $"{elapsed.TotalSeconds:0.0} s") : $"{(int)elapsed.TotalMinutes} min {elapsed.Seconds} s";
        var (title, tone, text) = ok ? ("✓ Completado", Tone.Success, $"{operation} · {time}")
            : cancelled ? ("▲ Cancelado", Tone.Warning, $"{operation} · la detuviste a los {time}")
            : ("✗ No se completó", Tone.Danger, $"{operation} · {time}{(error is null ? "" : $" · {error}")}");
        var width = Math.Min(Terminal.Size.Width - 1, 90);
        Console.WriteLine();
        foreach (var line in Lines.Box(title, Lines.Wrap([new Note(text)], width - 4), width, tone))
        {
            Terminal.Write(line);
            Console.WriteLine();
        }
    }
}
