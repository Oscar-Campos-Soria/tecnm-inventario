using System.Diagnostics;

namespace TecnmCli.Tui;

/// <summary>Lo que devuelve una pregunta: la respuesta, qué se consultó y el modelo que atendió.</summary>
internal sealed record TecsitoReply(string Answer, IReadOnlyList<string> Notes, string? Model);

/// <summary>Chat con Tecsito a pantalla completa. Cómo se pregunta lo decide quien llama (ask).</summary>
internal static class TecsitoChat
{
    /// <summary>El mismo tope que valida la API (AssistantValidators).</summary>
    public const int MaxQuestion = 500;
    private const int TypingMs = 1500;

    private static readonly (string Key, string Action)[] Keys = [("Enter", "preguntar"), ("Esc", "salir"), ("↑↓", "desplazar")];

    public static void Show(Func<string, CancellationToken, Task<TecsitoReply>> ask) => ShowAsync(ask).GetAwaiter().GetResult();

    private static async Task ShowAsync(Func<string, CancellationToken, Task<TecsitoReply>> ask)
    {
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(OperationScope.Token);
        using var terminal = new Terminal();
        var clock = Stopwatch.StartNew();
        List<Note> history = [.. Said("Tecsito", "¡Hola! Soy Tecsito. Pregúntame por equipos, tickets, incidentes o cómo se hace algo en el sistema.", Tone.Primary)];
        var (input, up, model, spoke) = ("", 0, "", TimeSpan.Zero);
        Task<TecsitoReply>? pending = null;
        try
        {
            while (true)
            {
                if (pending is { IsCompleted: true })
                {
                    if (pending.IsCompletedSuccessfully)
                    {
                        var reply = pending.Result;
                        history.AddRange(Said("Tecsito", reply.Answer, Tone.Primary));
                        history.InsertRange(history.Count - 1, reply.Notes.Select(n => new Note(Lines.Clean($"  · {n}"), Tone.Muted)));
                        model = reply.Model ?? model;
                    }
                    else history.AddRange(Said("No se pudo", pending.Exception?.InnerException?.Message ?? "Se canceló.", Tone.Danger));
                    (pending, up, spoke) = (null, 0, clock.Elapsed);
                }
                var mood = pending is not null ? TecsitoMood.Thinking
                    : clock.Elapsed - spoke < TimeSpan.FromMilliseconds(TypingMs) ? TecsitoMood.Talking : TecsitoMood.Idle;
                terminal.Draw((width, height) => Frame(history, input, mood, model, ref up, width, height, clock.Elapsed));

                if (await terminal.KeyAsync(AnimationService.Tick) is not { } key) continue;
                // Todo lo que ya está escrito (texto pegado) se lee antes de volver a dibujar.
                while (true)
                {
                    switch (key.Key)
                    {
                        case ConsoleKey.Escape: return;
                        case ConsoleKey.UpArrow: up++; break;
                        case ConsoleKey.DownArrow: up = Math.Max(up - 1, 0); break;
                        case ConsoleKey.PageUp: up += 10; break;
                        case ConsoleKey.PageDown: up = Math.Max(up - 10, 0); break;
                        case ConsoleKey.Backspace: input = input.Length > 0 ? input[..^1] : input; break;
                        case ConsoleKey.Enter when pending is null && input.Trim().Length > 0:
                            history.AddRange(Said("Tú", input.Trim(), Tone.Success));
                            pending = ask(input.Trim(), cancel.Token);
                            (input, up) = ("", 0);
                            break;
                        default:
                            if (!char.IsControl(key.KeyChar) && !char.IsSurrogate(key.KeyChar) && input.Length < MaxQuestion) input += key.KeyChar;
                            break;
                    }
                    if (!Console.KeyAvailable) break;
                    key = Console.ReadKey(intercept: true);
                }
            }
        }
        // Ctrl+C: es otra forma de salir del chat.
        catch (OperationCanceledException) when (OperationScope.Token.IsCancellationRequested) { }
        finally { cancel.Cancel(); }
    }

    /// <summary>Un mensaje: quién, el texto sin Markdown ni secuencias de control (cita textos de otros usuarios) y un renglón en blanco.</summary>
    public static List<Note> Said(string who, string text, Tone tone) =>
    [
        new(who, tone),
        .. text.Split('\n').Select(l => Lines.Clean(l).Replace("**", "").TrimStart('#').TrimEnd()).Where(l => l.Length > 0).Select(l => new Note($"  {l}")),
        new(""),
    ];

    /// <summary>up = renglones hacia arriba desde el final; se ajusta a lo que hay.</summary>
    public static List<Span[]> Frame(IReadOnlyList<Note> history, string input, TecsitoMood mood, string model, ref int up, int width, int height, TimeSpan now)
    {
        var usable = Math.Max(width - 1, 1);
        var state = mood switch
        {
            TecsitoMood.Thinking => new Span($"{AnimationService.Spinner(now)} Pensando…", Tone.Warning),
            TecsitoMood.Talking => new Span("● Respondiendo", Tone.Success),
            _ => new Span("● En línea", Tone.Success),
        };
        // En una ventana baja o angosta el icono cede su lugar a la conversación.
        var big = height >= 18 && usable >= 40;
        List<Span[]> header = big
            ? Lines.Beside([.. TecsitoIcon.Lines(mood, now).Select(l => (Span[])[new Span(" "), .. l])], TecsitoIcon.Width + 2,
                [[], [], [new Span("Tecsito", Tone.Strong)], [new Span("Asistente del inventario TecNM", Tone.Muted)], [state], [new Span(model.Length == 0 ? "" : $"modelo: {Lines.Clean(model)}", Tone.Muted)]])
            : [[new Span("Tecsito ", Tone.Primary), state]];

        // El final de lo escrito siempre a la vista.
        var room = Math.Max(usable - 7, 1);
        var typed = input.Length > room ? $"…{input[^(room - 1)..]}" : input;
        Span[] prompt = [new Span("❯ ", Tone.Primary), new Span(typed), new Span(AnimationService.Pulse(now) ? "▌" : " ", Tone.Primary)];
        List<Span[]> bottom = height >= 8 ? [.. Lines.Box("", [prompt], usable), FooterNavigation.Line(Keys, usable)] : [prompt];

        var view = Math.Max(height - header.Count - bottom.Count, 0);
        var lines = Lines.Wrap(history, usable);
        up = Math.Clamp(up, 0, Math.Max(lines.Count - view, 0));
        var body = lines.Skip(Math.Max(lines.Count - view - up, 0)).Take(view).ToList();
        while (body.Count < view) body.Add([]);
        return [.. header.Concat(body).Concat(bottom).Select(l => Lines.Clip(l, usable)).TakeLast(Math.Max(height, 1))];
    }
}
