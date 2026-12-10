namespace TecnmCli.Tui;

/// <summary>Una opción: tecla (atajo), texto, sección, comando directo equivalente y para qué sirve. Danger = interrumpe o borra.</summary>
internal sealed record MenuItem(string Key, string Label, string Section = "", string? Command = null, string? Description = null, bool Danger = false);

/// <summary>Opciones seguidas de la misma sección.</summary>
internal sealed record MenuSection(string Title, IReadOnlyList<MenuItem> Items)
{
    public static List<MenuSection> Group(IReadOnlyList<MenuItem> items)
    {
        var sections = new List<MenuSection>();
        foreach (var item in items)
        {
            if (sections.Count > 0 && sections[^1].Title == item.Section) ((List<MenuItem>)sections[^1].Items).Add(item);
            else sections.Add(new MenuSection(item.Section, new List<MenuItem> { item }));
        }
        return sections;
    }
}

/// <summary>Lista de opciones por secciones. Si no cabe se desplaza, y lo elegido siempre queda a la vista.</summary>
internal static class NavigationMenu
{
    public static int CompactRows(IReadOnlyList<MenuItem> items) => Build(items, 0, 40, spaced: false).Lines.Count;

    public static List<Span[]> Lines(IReadOnlyList<MenuItem> items, int selected, int width, int rows)
    {
        var (lines, at) = Build(items, selected, width, spaced: true);
        if (lines.Count > rows) (lines, at) = Build(items, selected, width, spaced: false);
        if (lines.Count <= rows) return lines;

        var start = Math.Clamp(at - rows / 2, 0, lines.Count - rows);
        var view = lines.GetRange(start, rows);
        if (rows < 3) return view;
        if (start > 0) view[0] = [new Span("  ↑ más", Tone.Muted)];
        if (start + rows < lines.Count) view[^1] = [new Span("  ↓ más", Tone.Muted)];
        return view;
    }

    private static (List<Span[]> Lines, int Selected) Build(IReadOnlyList<MenuItem> items, int selected, int width, bool spaced)
    {
        var lines = new List<Span[]>();
        var (index, at) = (0, 0);
        foreach (var section in MenuSection.Group(items))
        {
            if (spaced && lines.Count > 0) lines.Add([]);
            if (!string.IsNullOrWhiteSpace(section.Title)) lines.Add([new Span(Tui.Lines.Fit(section.Title.ToUpperInvariant(), width), Tone.Info)]);
            foreach (var item in section.Items)
            {
                if (index++ == selected)
                {
                    at = lines.Count;
                    lines.Add([new Span(Tui.Lines.Fit($"❯ {item.Key}  {item.Label}", width).PadRight(width), item.Danger ? Tone.SelectedDanger : Tone.Selected)]);
                }
                else lines.Add(Tui.Lines.Clip([new Span($"  {item.Key}  ", Tone.Primary), new Span(item.Label)], width));
            }
        }
        return (lines, at);
    }
}
