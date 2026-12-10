using System.Text;

namespace TecnmCli.Tui;

/// <summary>Piezas para componer pantallas como líneas. No toca la consola.</summary>
internal static class Lines
{
    public static int Length(Span[] line) => line.Sum(s => s.Text.Length);

    public static string Fit(string text, int width) =>
        text.Length <= width ? text : width < 1 ? "" : string.Concat(text.AsSpan(0, width - 1), "…");

    public static Span[] Clip(Span[] line, int width)
    {
        if (Length(line) <= width) return line;
        var (clipped, left) = (new List<Span>(), width);
        foreach (var span in line)
        {
            if (left <= 0) break;
            clipped.Add(span with { Text = Fit(span.Text, left) });
            left -= span.Text.Length;
        }
        return [.. clipped];
    }

    /// <summary>Corta por palabras y conserva la sangría; una palabra más larga que el ancho (una URL) se parte.</summary>
    public static List<string> Wrap(string text, int width)
    {
        width = Math.Max(width, 1);
        var indent = text[..(text.Length - text.TrimStart().Length)];
        if (indent.Length > width / 2) indent = "";
        var lines = new List<string>();
        while (text.Length > width)
        {
            var cut = text.LastIndexOf(' ', width);
            if (cut <= 0 || string.IsNullOrWhiteSpace(text[..cut])) cut = width;
            lines.Add(text[..cut].TrimEnd());
            text = indent + text[cut..].TrimStart();
        }
        lines.Add(text);
        return lines;
    }

    public static List<Span[]> Wrap(IEnumerable<Note> notes, int width) =>
        notes.SelectMany(n => Wrap(n.Text, width).Select(l => new[] { new Span(l, n.Tone) })).ToList();

    /// <summary>Panel de borde redondeado con título en el borde.</summary>
    public static List<Span[]> Box(string title, IReadOnlyList<Span[]> body, int width, Tone border = Tone.Border)
    {
        if (width < 8) return [.. body.Select(l => Clip(l, width))];
        var inner = width - 4;
        title = title.Length == 0 ? "" : $" {Fit(title, inner - 2)} ";
        return
        [
            [new Span("╭─", border), new Span(title, Tone.Primary), new Span($"{new string('─', width - 3 - title.Length)}╮", border)],
            .. body.Select(l => Clip(l, inner)).Select(l => (Span[])
                [new Span("│ ", border), .. l, new Span($"{new string(' ', inner - Length(l))} │", border)]),
            [new Span($"╰{new string('─', width - 2)}╯", border)],
        ];
    }

    public static List<Span[]> Beside(List<Span[]> left, int leftWidth, List<Span[]> right)
    {
        var rows = new List<Span[]>();
        for (var i = 0; i < Math.Max(left.Count, right.Count); i++)
        {
            var line = i < left.Count ? left[i] : [];
            rows.Add(i < right.Count ? [.. line, new Span(new string(' ', Math.Max(leftWidth + 1 - Length(line), 0))), .. right[i]] : line);
        }
        return rows;
    }

    /// <summary>Texto ajeno (logs, documentos) sin secuencias de control, que podrían mover el cursor, ni emojis, que ocupan dos columnas.</summary>
    public static string Clean(string text)
    {
        var clean = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '\x1b' && i + 1 < text.Length && text[i + 1] == '[')
            {
                // Secuencia CSI: termina en el primer carácter de @ a ~.
                for (i += 2; i < text.Length && text[i] is < '@' or > '~'; i++) { }
            }
            else if (c == '\t') clean.Append("    ");
            else if (c == '✅') clean.Append('✓');
            else if (!char.IsControl(c) && !char.IsSurrogate(c) && c != '️') clean.Append(c);
        }
        return clean.ToString();
    }
}
