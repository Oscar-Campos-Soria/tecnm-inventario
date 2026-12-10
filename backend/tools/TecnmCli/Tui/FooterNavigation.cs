namespace TecnmCli.Tui;

/// <summary>Barra inferior con las teclas disponibles. Si no caben todas, se quedan las primeras (las más importantes).</summary>
internal static class FooterNavigation
{
    public static readonly (string Key, string Action)[] Menu = [("↑↓", "mover"), ("Enter", "ejecutar"), ("Esc", "regresar"), ("Tecla", "atajo directo")];
    public static readonly (string Key, string Action)[] Viewer = [("Esc", "regresar"), ("↑↓", "desplazar"), ("Tab", "cambiar vista"), ("AvPág/RePág", "página"), ("Inicio/Fin", "extremos")];

    public static Span[] Line((string Key, string Action)[] keys, int width)
    {
        var line = new List<Span>();
        foreach (var (key, action) in keys)
        {
            Span[] hint = [new Span($" {key}", Tone.Primary), new Span($" {action}  ", Tone.Muted)];
            if (Lines.Length([.. line]) + Lines.Length(hint) > width) break;
            line.AddRange(hint);
        }
        return [.. line];
    }
}
