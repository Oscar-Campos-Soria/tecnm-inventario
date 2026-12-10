namespace TecnmCli.Tui;

internal enum TecsitoMood { Idle, Thinking, Talking }

/// <summary>
/// Tecsito en medios bloques: los mismos 12x12 píxeles de TecsitoIcon.vue (si cambia uno, cambia el otro).
/// Función del tiempo, como AnimationService: en reposo respira y parpadea; pensando salta y le late la antena; hablando mueve la boca.
/// </summary>
internal static class TecsitoIcon
{
    public const int Width = 12;
    public const int Height = 7;

    // A = antena, # = cuerpo, o = ojo, b = boca.
    private static readonly string[] Pixels =
    [
        ".....AA.....",
        ".....##.....",
        ".##########.",
        ".##########.",
        "###oo##oo###",
        "###oo##oo###",
        "############",
        ".###bbbb###.",
        ".##########.",
        "..########..",
        "..########..",
        "...##..##...",
    ];

    public static List<Span[]> Lines(TecsitoMood mood, TimeSpan now)
    {
        var ms = AnimationService.Enabled ? (long)now.TotalMilliseconds : 1000;
        var moving = AnimationService.Enabled;
        // Sube un píxel (medio renglón).
        var up = moving && mood switch { TecsitoMood.Thinking => ms / 250 % 2 == 1, TecsitoMood.Talking => ms / 400 % 2 == 1, _ => ms / 1200 % 2 == 1 };
        var blink = moving && ms % 4000 >= 3800;
        var closed = mood == TecsitoMood.Talking && moving && ms / 160 % 2 == 1;
        var antenna = mood == TecsitoMood.Thinking && moving && ms / 250 % 2 == 1 ? Tone.Warning : Tone.Info;

        char At(int x, int y) => y < 0 || y >= Pixels.Length ? '.' : Pixels[y][x];
        bool On(int x, int y) => At(x, y) switch
        {
            '.' => false,
            'o' => blink && y == 4,
            'b' => closed,
            _ => true,
        };

        var rows = new List<Span[]>();
        for (var row = 0; row < Height; row++)
        {
            var y = row * 2 - (up ? 0 : 1);
            var line = new List<Span>();
            for (var x = 0; x < Width; x++)
            {
                var block = (On(x, y), On(x, y + 1)) switch { (true, true) => "█", (true, false) => "▀", (false, true) => "▄", _ => " " };
                line.Add(new Span(block, At(x, y) == 'A' || At(x, y + 1) == 'A' ? antenna : Tone.Primary));
            }
            rows.Add([.. line]);
        }
        return rows;
    }
}
