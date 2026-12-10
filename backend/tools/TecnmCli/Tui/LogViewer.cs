using System.Diagnostics;

namespace TecnmCli.Tui;

/// <summary>Una pestaña del visor. Every = cada cuánto se vuelve a leer; Follow = sigue el final mientras no subas.</summary>
internal sealed record ViewerPage(string Title, Func<IReadOnlyList<Note>> Load, TimeSpan? Every = null, bool Follow = false);

/// <summary>Visor a pantalla completa con desplazamiento: logs en vivo, estado detallado, documentación y comandos.</summary>
internal static class LogViewer
{
    public static void Show(string title, params ViewerPage[] pages) => ShowAsync(title, pages).GetAwaiter().GetResult();

    private static async Task ShowAsync(string title, ViewerPage[] pages)
    {
        using var terminal = new Terminal();
        var clock = Stopwatch.StartNew();
        var (page, top, follow, loadedAt) = (0, 0, pages[0].Follow, TimeSpan.Zero);
        IReadOnlyList<Note>? notes = null;
        Task<IReadOnlyList<Note>>? loading = null;
        var (view, last) = (1, 0);
        while (true)
        {
            if (loading is null && (notes is null || (pages[page].Every is { } every && clock.Elapsed - loadedAt >= every)))
                loading = Task.Run(pages[page].Load);
            if (loading is { IsCompleted: true })
            {
                notes = loading.IsCompletedSuccessfully ? loading.Result : [new Note($"No se pudo leer: {loading.Exception?.InnerException?.Message}", Tone.Danger)];
                (loading, loadedAt) = (null, clock.Elapsed);
            }

            terminal.Draw((width, height) =>
            {
                var usable = Math.Max(width - 1, 1);
                List<Span[]> lines = notes is null
                    ? [[StatusIndicator.Dot(Health.Checking, clock.Elapsed), new Span(" Cargando…", Tone.Muted)]]
                    : Lines.Wrap(notes, Math.Max(usable - 4, 1));
                view = Math.Max(height - 4, 1);
                last = Math.Max(lines.Count - view, 0);
                top = follow ? last : Math.Clamp(top, 0, last);
                return Frame(title, pages.Select(p => p.Title).ToList(), page, lines, top, usable, height);
            });

            if (await terminal.KeyAsync(AnimationService.Tick) is not { } key) continue;
            var turn = key.Key switch { ConsoleKey.Tab or ConsoleKey.RightArrow => 1, ConsoleKey.LeftArrow => pages.Length - 1, _ => 0 };
            if (turn > 0)
            {
                page = (page + turn) % pages.Length;
                (notes, loading, top, follow) = (null, null, 0, pages[page].Follow);
                continue;
            }
            switch (key.Key)
            {
                case ConsoleKey.UpArrow: top--; break;
                case ConsoleKey.DownArrow: top++; break;
                case ConsoleKey.PageUp: top -= view; break;
                case ConsoleKey.PageDown: top += view; break;
                case ConsoleKey.Home: top = 0; break;
                case ConsoleKey.End: top = last; break;
                case ConsoleKey.Escape or ConsoleKey.Enter: return;
            }
            // Al subir se deja de seguir el final; al volver abajo se retoma.
            follow = pages[page].Follow && top >= last;
        }
    }

    public static List<Span[]> Frame(string title, IReadOnlyList<string> tabs, int page, List<Span[]> lines, int top, int width, int height)
    {
        if (height < 5) return [.. lines.Skip(top).Take(Math.Max(height, 1)).Select(l => Lines.Clip(l, width))];
        var view = height - 4;
        var body = lines.Skip(top).Take(view).ToList();
        while (body.Count < view) body.Add([]);
        return
        [
            Lines.Clip([.. tabs.Select((t, i) => new Span($" {t} ", i == page ? Tone.Selected : Tone.Muted)),
                new Span($"  {Math.Min(top + 1, lines.Count)}-{Math.Min(top + view, lines.Count)} de {lines.Count}", Tone.Muted)], width),
            .. Lines.Box(title, body, width).Select(l => Lines.Clip(l, width)),
            FooterNavigation.Line(FooterNavigation.Viewer, width),
        ];
    }

    /// <summary>Tono de una línea de log por su nivel (formato de ASP.NET y códigos 5xx de nginx).</summary>
    public static Note LogLine(string line)
    {
        var text = Lines.Clean(line);
        bool Has(string word) => text.Contains(word, StringComparison.OrdinalIgnoreCase);
        return new Note(text, Has("fail:") || Has("crit:") || Has("[error]") || Has("exception") || Has("HTTP/1.1\" 5") ? Tone.Danger
            : Has("warn:") || Has("[warn]") ? Tone.Warning : Tone.Text);
    }
}
