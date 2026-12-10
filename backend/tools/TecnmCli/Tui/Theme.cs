using Spectre.Console;

namespace TecnmCli.Tui;

/// <summary>Qué significa un texto, no de qué color es: el color sale solo de Theme.</summary>
internal enum Tone { Text, Strong, Primary, Shine, Info, Success, SuccessDim, Warning, Danger, Muted, Border, Selected, SelectedDanger }

/// <summary>Trozo de una línea con su tono.</summary>
internal readonly record struct Span(string Text, Tone Tone = Tone.Text);

/// <summary>Renglón de texto con su tono, todavía sin acomodar al ancho.</summary>
internal readonly record struct Note(string Text, Tone Tone = Tone.Text);

/// <summary>
/// Paleta única. No pinta el fondo (se respeta el de la terminal) y usa tonos que también se leen en una clara.
/// Spectre baja los colores a 256, 16 o ninguno (NO_COLOR) según lo que soporte la terminal.
/// </summary>
internal static class Theme
{
    private static readonly Color Electric = new(37, 132, 255);
    private static readonly Color Red = new(235, 80, 80);

    public static Style Style(Tone tone) => tone switch
    {
        Tone.Strong => new Style(decoration: Decoration.Bold),
        Tone.Primary => new Style(Electric, decoration: Decoration.Bold),
        Tone.Shine => new Style(new Color(150, 215, 255), decoration: Decoration.Bold),
        Tone.Info => new Style(new Color(0, 178, 212)),
        Tone.Success => new Style(new Color(34, 190, 98)),
        Tone.SuccessDim => new Style(new Color(24, 120, 66)),
        Tone.Warning => new Style(new Color(224, 160, 0)),
        Tone.Danger => new Style(Red),
        Tone.Muted => new Style(new Color(132, 136, 144)),
        Tone.Border => new Style(new Color(84, 92, 106)),
        Tone.Selected => new Style(Color.White, new Color(24, 96, 200), Decoration.Bold),
        Tone.SelectedDanger => new Style(Color.White, new Color(176, 42, 42), Decoration.Bold),
        _ => Spectre.Console.Style.Plain,
    };
}
