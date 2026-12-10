using System.Text;
using TecnmCli.Tui;

namespace TecnmCli;

/// <summary>
/// Entrada y salida de las operaciones: lo único de la interfaz que conocen Deployment y Sandbox. En una terminal delega en Tui/.
/// Con --json no imprime nada: junta los mensajes y Commands escribe un solo objeto.
/// Con stdin redirigido lee líneas (scripts y pruebas) y el menú se elige escribiendo la tecla.
/// </summary>
internal static class Ui
{
    public static bool Json { get; set; }
    public static List<CliMessage> Messages { get; } = [];
    /// <summary>Último error mostrado: es el "error" del JSON cuando una operación devuelve false.</summary>
    public static string? LastError { get; set; }

    /// <summary>Hay una persona frente a una terminal que sabe mover el cursor.</summary>
    public static bool Interactive => !Json && !Console.IsInputRedirected && !Console.IsOutputRedirected
        && Environment.GetEnvironmentVariable("TERM") != "dumb";

    // Lo que escribe una operación mientras se captura, para mostrarlo dentro de un panel o del visor.
    [ThreadStatic] private static List<Note>? _captured;

    public static List<Note> Capture(Action write)
    {
        var notes = _captured = [];
        try { write(); }
        finally { _captured = null; }
        return notes;
    }

    public static void Title(string text)
    {
        if (_captured is not null)
        {
            if (_captured.Count > 0) _captured.Add(new Note(""));
            _captured.Add(new Note(text, Tone.Primary));
        }
        else if (Json) return;
        else if (!Interactive) Write($"\n== {text}", ConsoleColor.Cyan);
        else
        {
            var width = Math.Min(Terminal.Size.Width - 1, 90);
            var title = Lines.Fit(text, Math.Max(width - 5, 1));
            Console.WriteLine();
            Terminal.Write([new Span("── ", Tone.Border), new Span(title, Tone.Primary), new Span($" {new string('─', Math.Max(width - title.Length - 4, 0))}", Tone.Border)]);
            Console.WriteLine();
        }
    }

    public static void Ok(string text) => Emit("ok", text, "✓", Tone.Success, ConsoleColor.Green);
    public static void Warn(string text) => Emit("warn", text, "!", Tone.Warning, ConsoleColor.Yellow);
    public static void Info(string text) => Emit("info", text, "", Tone.Text, null);

    public static void Error(string text)
    {
        LastError = text;
        Emit("error", text, "✗", Tone.Danger, ConsoleColor.Red);
    }

    /// <summary>Salida de docker, git, etc. En modo JSON va a messages en vez de la pantalla.</summary>
    public static void Output(string text)
    {
        if (text.Length > 0) Messages.Add(new CliMessage("output", text.TrimEnd()));
    }

    /// <summary>Puntos y porcentajes de espera: solo para personas.</summary>
    public static void Progress(string text)
    {
        if (!Json) Console.Write(text);
    }

    private static void Emit(string level, string text, string icon, Tone tone, ConsoleColor? color)
    {
        var line = icon.Length == 0 ? text : $"{icon} {text}";
        if (_captured is not null) _captured.AddRange(line.Split('\n').Where(l => l.Trim().Length > 0).Select(l => new Note(l.TrimEnd(), tone)));
        else if (Json) Messages.Add(new CliMessage(level, text));
        else if (color is null) Console.WriteLine(text);
        else if (Interactive) NotificationService.Message(icon, tone, text);
        else Write(line, color.Value);
    }

    private static void Write(string text, ConsoleColor color)
    {
        var previous = Console.ForegroundColor;
        Console.ForegroundColor = color;
        Console.WriteLine(text);
        Console.ForegroundColor = previous;
    }

    // -------------------------------------------------------------- preguntas

    public static string Ask(string question, string? defaultValue = null)
    {
        if (Interactive) Terminal.Write([new Span("? ", Tone.Primary)]);
        Console.Write(defaultValue is null ? $"{question}: " : $"{question} [{defaultValue}]: ");
        var line = Console.ReadLine();
        // En una terminal, null es Ctrl+C: no debe contar como aceptar el valor por omisión.
        if (line is null && Interactive)
        {
            // ReadLine regresa antes de que llegue el aviso de Ctrl+C: si la operación terminara ya, ese aviso cerraría tecnm.
            OperationScope.Token.WaitHandle.WaitOne(TimeSpan.FromSeconds(1));
            throw new OperationCanceledException();
        }
        var answer = line?.Trim() ?? string.Empty;
        return answer.Length == 0 && defaultValue is not null ? defaultValue : answer;
    }

    /// <summary>Sí o no con flechas, S/N o Esc (no). Empieza en No. danger = interrumpe el servicio o borra datos.</summary>
    public static bool Confirm(string question, bool danger = false)
    {
        if (!Interactive) return Ask($"{question} (s/n)", "n").StartsWith("s", StringComparison.OrdinalIgnoreCase);

        Console.WriteLine();
        NotificationService.Message(danger ? "▲" : "?", danger ? Tone.Danger : Tone.Primary, question);
        var yes = false;
        while (true)
        {
            Console.Write('\r');
            Terminal.Write(
            [
                new Span("  "), new Span(yes ? "  No  " : "❯ No  ", yes ? Tone.Muted : Tone.Selected),
                new Span("  "), new Span(yes ? "❯ Sí  " : "  Sí  ", !yes ? Tone.Muted : danger ? Tone.SelectedDanger : Tone.Selected),
            ]);
            var key = Terminal.ReadKey().Key;
            if (key is ConsoleKey.LeftArrow or ConsoleKey.RightArrow or ConsoleKey.UpArrow or ConsoleKey.DownArrow or ConsoleKey.Tab) yes = !yes;
            bool? answer = key switch
            {
                ConsoleKey.Enter => yes,
                ConsoleKey.S => true,
                ConsoleKey.N or ConsoleKey.Escape => false,
                _ => null,
            };
            if (answer is null) continue;
            Console.WriteLine();
            return answer.Value;
        }
    }

    /// <summary>Lee una contraseña sin mostrarla; Tab la muestra u oculta (la "lupa") mientras se escribe.</summary>
    public static string Secret(string question)
    {
        if (Console.IsInputRedirected)
        {
            Console.Write($"{question}: ");
            return Console.ReadLine() ?? string.Empty;
        }

        Terminal.Write([new Span("? ", Tone.Primary), new Span($"{question}: "), new Span("(Tab = mostrar/ocultar) ", Tone.Muted)]);
        var buffer = new StringBuilder();
        var shown = false;
        while (true)
        {
            var key = Terminal.ReadKey();
            if (key.Key == ConsoleKey.Enter) break;
            if (key.Key == ConsoleKey.Tab)
            {
                shown = !shown;
                // Redibuja lo escrito: en claro o borrado, sin salto de línea.
                Console.Write(shown ? buffer.ToString() : new string('\b', buffer.Length) + new string(' ', buffer.Length) + new string('\b', buffer.Length));
            }
            else if (key.Key == ConsoleKey.Backspace)
            {
                if (buffer.Length > 0)
                {
                    buffer.Length--;
                    if (shown) Console.Write("\b \b");
                }
            }
            else if (!char.IsControl(key.KeyChar))
            {
                buffer.Append(key.KeyChar);
                if (shown) Console.Write(key.KeyChar);
            }
        }
        Console.WriteLine();
        return buffer.ToString();
    }

    public static void Pause()
    {
        if (!Interactive) return;
        Console.WriteLine();
        Terminal.Write(FooterNavigation.Line([("Enter", "volver al menú")], 40));
        while (Terminal.ReadKey().Key is not (ConsoleKey.Enter or ConsoleKey.Escape)) { }
    }

    // ------------------------------------------------------------------ menú

    /// <summary>Submenú con un panel de información fija. Devuelve la tecla elegida ("0" = regresar).</summary>
    public static string Choose(string title, IReadOnlyList<MenuItem> items, IReadOnlyList<Note>? info = null, string infoTitle = "Información")
    {
        if (!Interactive) return ChooseText(items, (info ?? []).Select(n => n.Text));
        // Resumido: la primera línea y lo que pide atención.
        List<Span[]> Info(int width, bool brief, TimeSpan now) =>
            Lines.Wrap(info!.Where((n, i) => n.Text.Length > 0 && (!brief || i == 0 || n.Tone is Tone.Warning or Tone.Danger)), width);
        return MenuView.Show(new MenuModel(title, items, info is null ? null : Info, () => infoTitle));
    }

    /// <summary>El menú sin terminal: se elige escribiendo la tecla.</summary>
    public static string ChooseText(IReadOnlyList<MenuItem> items, IEnumerable<string> header)
    {
        foreach (var line in header) Console.WriteLine(line);
        Console.WriteLine();
        foreach (var item in items) Console.WriteLine($"  {item.Key}) {item.Label}");
        return Ask("Opción", "0").ToUpperInvariant();
    }
}

internal sealed record CliMessage(string Level, string Text);
