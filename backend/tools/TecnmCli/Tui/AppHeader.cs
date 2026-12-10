namespace TecnmCli.Tui;

internal enum HeaderSize { Big, Small, Tiny, None }

internal sealed record AppInfo(string Version, string? Commit, string Machine)
{
    public const string Name = "Inventario de activos tecnológicos";
    public string Context => string.Join(" · ", new[] { $"v{Version}", Commit is null ? null : $"código {Commit}", Machine }.OfType<string>());
}

/// <summary>Identidad de TECNM, nombre del sistema, versión y equipo.</summary>
internal static class AppHeader
{
    public const int BigWidth = 48;

    // Letras de bloque (estilo "ANSI Shadow"), una por arreglo para que las columnas siempre cuadren.
    private static readonly string[][] Letters =
    [
        ["████████╗", "╚══██╔══╝", "   ██║   ", "   ██║   ", "   ██║   ", "   ╚═╝   "],
        ["███████╗", "██╔════╝", "█████╗  ", "██╔══╝  ", "███████╗", "╚══════╝"],
        [" ██████╗", "██╔════╝", "██║     ", "██║     ", "╚██████╗", " ╚═════╝"],
        ["███╗   ██╗", "████╗  ██║", "██╔██╗ ██║", "██║╚██╗██║", "██║ ╚████║", "╚═╝  ╚═══╝"],
        ["███╗   ███╗", "████╗ ████║", "██╔████╔██║", "██║╚██╔╝██║", "██║ ╚═╝ ██║", "╚═╝     ╚═╝"],
    ];

    // El mismo nombre en dos renglones, para ventanas donde no caben las letras grandes.
    private static readonly string[] SmallLetters = ["▀█▀ █▀▀ █▀▀ █▄ █ █▀▄▀█", " █  ██▄ █▄▄ █ ▀█ █ ▀ █"];

    public static List<Span[]> Lines(AppInfo app, HeaderSize size, TimeSpan now) => size switch
    {
        HeaderSize.Big =>
        [
            .. Enumerable.Range(0, Letters[0].Length).Select(row => Letter(string.Concat(Letters.Select(l => l[row])), row, now)),
            [new Span($" {AppInfo.Name}", Tone.Strong)],
            [new Span($" {app.Context}", Tone.Muted)],
        ],
        HeaderSize.Small =>
        [
            [.. Letter(SmallLetters[0], 0, now), new Span("  "), new Span(AppInfo.Name, Tone.Strong)],
            [.. Letter(SmallLetters[1], 1, now), new Span("  "), new Span(app.Context, Tone.Muted)],
        ],
        HeaderSize.Tiny => [[new Span(" TECNM ", Tone.Primary), new Span($"v{app.Version}", Tone.Muted)]],
        _ => [],
    };

    /// <summary>Las letras aparecen de izquierda a derecha y después las cruza un destello. El relleno y el borde llevan tonos distintos.</summary>
    private static Span[] Letter(string text, int row, TimeSpan now)
    {
        var visible = (int)(text.Length * AnimationService.Ease(now, 450));
        var spans = new List<Span> { new(" ") };
        for (var i = 0; i < text.Length; i++)
        {
            // Lo que aún no aparece va en blanco: el texto de al lado no se recorre.
            var c = i < visible ? text[i] : ' ';
            var tone = c == ' ' ? spans[^1].Tone : c is '█' or '▀' or '▄' ? AnimationService.Shine(now, i, row, text.Length, Tone.Primary) : Tone.Border;
            if (spans[^1].Tone == tone) spans[^1] = new Span(spans[^1].Text + c, tone);
            else spans.Add(new Span(c.ToString(), tone));
        }
        return [.. spans];
    }
}
