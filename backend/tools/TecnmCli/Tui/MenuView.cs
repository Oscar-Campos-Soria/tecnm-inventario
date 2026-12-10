using System.Diagnostics;

namespace TecnmCli.Tui;

/// <summary>Qué muestra un menú. Info(ancho, resumido, tiempo) son las líneas del panel lateral; Brand, el encabezado del dashboard.</summary>
internal sealed record MenuModel(string Title, IReadOnlyList<MenuItem> Items, Func<int, bool, TimeSpan, List<Span[]>>? Info = null,
    Func<string>? InfoTitle = null, AppInfo? Brand = null);

/// <summary>
/// Vista de menú: compone los componentes según el tamaño de la terminal. Ancha = navegación a la izquierda y estado a la derecha;
/// angosta = apilada; baja = resumen del estado y lista con desplazamiento.
/// </summary>
internal static class MenuView
{
    private const int WideFrom = 100;
    private const int MenuMin = 44;

    public static string Show(MenuModel model, string? selectedKey = null) => ShowAsync(model, selectedKey).GetAwaiter().GetResult();

    private static async Task<string> ShowAsync(MenuModel model, string? selectedKey)
    {
        var items = model.Items;
        var selected = Math.Max(items.ToList().FindIndex(i => i.Key == selectedKey), 0);
        using var terminal = new Terminal();
        var clock = Stopwatch.StartNew();
        while (true)
        {
            terminal.Draw((width, height) => AnimationService.Reveal(Frame(model, selected, width, height, clock.Elapsed), clock.Elapsed));
            if (await terminal.KeyAsync(AnimationService.Tick) is not { } key) continue;
            switch (key.Key)
            {
                case ConsoleKey.UpArrow: selected = (selected + items.Count - 1) % items.Count; break;
                case ConsoleKey.DownArrow: selected = (selected + 1) % items.Count; break;
                case ConsoleKey.Home: selected = 0; break;
                case ConsoleKey.End: selected = items.Count - 1; break;
                case ConsoleKey.Enter: return items[selected].Key;
                case ConsoleKey.Escape: return "0";
                default:
                    var typed = char.ToUpperInvariant(key.KeyChar).ToString();
                    if (items.Any(i => i.Key == typed)) return typed;
                    break;
            }
        }
    }

    /// <summary>La pantalla completa como líneas: nunca pasa del ancho ni del alto. Solo calcula, para poder probarla.</summary>
    public static List<Span[]> Frame(MenuModel model, int selected, int width, int height, TimeSpan now)
    {
        // La última columna queda libre: escribir en ella hace saltar de línea a algunas terminales.
        var usable = Math.Max(width - 1, 1);
        var rows = height > 3 ? height - 1 : Math.Max(height, 1);
        var body = usable >= WideFrom && model.Info is not null ? Wide(model, selected, usable, rows, now) : Stacked(model, selected, usable, rows, now);
        var frame = body.Take(rows).Select(l => Lines.Clip(l, usable)).ToList();
        if (height > 3) frame.Add(FooterNavigation.Line(FooterNavigation.Menu, usable));
        return frame;
    }

    private static List<Span[]> Wide(MenuModel model, int selected, int width, int rows, TimeSpan now)
    {
        var menuWidth = Math.Clamp(model.Items.Max(i => i.Label.Length) + 9, MenuMin, width / 2);
        var sideWidth = width - menuWidth - 1;
        List<Span[]> side = [];
        foreach (var (size, brief, detail) in new[]
            { (HeaderSize.Big, false, true), (HeaderSize.Big, true, true), (HeaderSize.Small, true, true), (HeaderSize.Small, true, false), (HeaderSize.None, true, false) })
        {
            if (size == HeaderSize.Big && sideWidth < AppHeader.BigWidth) continue;
            side = [.. Header(model, size, now), .. InfoBox(model, sideWidth, brief, now), .. detail ? Detail(model.Items, selected, sideWidth, boxed: true) : []];
            if (side.Count <= rows) break;
        }
        return Lines.Beside(MenuBox(model, selected, menuWidth, rows), menuWidth, side);
    }

    private static List<Span[]> Stacked(MenuModel model, int selected, int width, int rows, TimeSpan now)
    {
        var all = NavigationMenu.CompactRows(model.Items) + 2;
        // De más a menos completo; least = renglones que como mínimo se le dejan al menú.
        foreach (var (size, info, detail, least) in new[]
        {
            (HeaderSize.Big, 2, true, all), (HeaderSize.Big, 1, true, all), (HeaderSize.Small, 2, true, all), (HeaderSize.Small, 1, true, Math.Min(all, 10)),
            (HeaderSize.Small, 1, false, Math.Min(all, 8)), (HeaderSize.Tiny, 1, false, 6), (HeaderSize.Tiny, 0, false, 4),
        })
        {
            if (size == HeaderSize.Big && width < AppHeader.BigWidth) continue;
            List<Span[]> top =
            [
                .. Header(model, size, now),
                .. info == 2 ? InfoBox(model, width, brief: false, now)
                    : info == 1 && model.Info is { } brief ? brief(width - 1, true, now).Select(l => (Span[])[new Span(" "), .. l]) : [],
            ];
            List<Span[]> bottom = detail ? Detail(model.Items, selected, width, boxed: false) : [];
            var left = rows - top.Count - bottom.Count;
            if (left >= least) return [.. top, .. MenuBox(model, selected, width, left), .. bottom];
        }
        return NavigationMenu.Lines(model.Items, selected, width, rows);
    }

    private static List<Span[]> Header(MenuModel model, HeaderSize size, TimeSpan now) => model.Brand is { } app ? AppHeader.Lines(app, size, now) : [];

    private static List<Span[]> InfoBox(MenuModel model, int width, bool brief, TimeSpan now) =>
        model.Info is null ? [] : Lines.Box(model.InfoTitle?.Invoke() ?? "Información", model.Info(width - 4, brief, now), width);

    private static List<Span[]> MenuBox(MenuModel model, int selected, int width, int rows) => rows < 5 || width < 12
        ? NavigationMenu.Lines(model.Items, selected, width, rows)
        : Lines.Box(model.Title, NavigationMenu.Lines(model.Items, selected, width - 4, rows - 2), width);

    /// <summary>Para qué sirve lo elegido y su comando. Siempre del alto del más largo: si cambiara, toda la pantalla brincaría.</summary>
    private static List<Span[]> Detail(IReadOnlyList<MenuItem> items, int selected, int width, bool boxed)
    {
        var inner = boxed ? width - 4 : width - 1;
        List<Span[]> Of(MenuItem item) => Lines.Wrap(new[]
        {
            new Note(item.Description ?? ""), new Note(item.Command is null ? "" : $"$ tecnm {item.Command}", Tone.Muted),
        }.Where(n => n.Text.Length > 0), inner);
        var tallest = items.Max(i => Of(i).Count);
        if (tallest == 0) return [];
        var lines = Of(items[selected]);
        while (lines.Count < tallest) lines.Add([]);
        return boxed ? Lines.Box(items[selected].Label, lines, width, items[selected].Danger ? Tone.Danger : Tone.Border)
            : lines.Select(l => (Span[])[new Span(" "), .. l]).ToList();
    }
}
