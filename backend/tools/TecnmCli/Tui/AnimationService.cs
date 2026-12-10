namespace TecnmCli.Tui;

/// <summary>
/// Animaciones como funciones del tiempo transcurrido: no tienen hilos ni estado, así que no compiten con las operaciones.
/// Se apagan con TECNM_NO_ANIM=1 (p. ej. en una conexión SSH lenta).
/// </summary>
internal static class AnimationService
{
    private static readonly string[] SpinnerFrames = ["⠋", "⠙", "⠹", "⠸", "⠼", "⠴", "⠦", "⠧", "⠇", "⠏"];

    public static bool Enabled { get; } = Environment.GetEnvironmentVariable("TECNM_NO_ANIM") is null or "" or "0";

    /// <summary>Cada cuánto se vuelve a calcular la pantalla; solo se escriben las líneas que cambian.</summary>
    public static readonly TimeSpan Tick = TimeSpan.FromMilliseconds(80);

    public static string Spinner(TimeSpan now) => Enabled ? SpinnerFrames[(int)(now / Tick) % SpinnerFrames.Length] : "…";

    /// <summary>Avance de 0 a 1 de una animación, con frenado al final.</summary>
    public static double Ease(TimeSpan now, int milliseconds)
    {
        if (!Enabled) return 1;
        var t = Math.Clamp(now.TotalMilliseconds / milliseconds, 0, 1);
        return 1 - Math.Pow(1 - t, 3);
    }

    public static bool Pulse(TimeSpan now) => !Enabled || (int)(now.TotalMilliseconds / 900) % 2 == 0;

    /// <summary>Destello que cruza las letras en diagonal cada 4 s; el resto del tiempo el tono no cambia (y no se reescribe nada).</summary>
    public static Tone Shine(TimeSpan now, int column, int row, int width, Tone rest)
    {
        var elapsed = now.TotalMilliseconds - 450;
        if (!Enabled || elapsed < 0) return rest;
        // Entra y sale por completo: empieza antes de la primera columna y termina después de la última.
        var center = elapsed % 4000 / 1200 * (width + 16) - 4;
        return Math.Abs(column + row - center) switch { <= 1.5 => Tone.Shine, <= 3.5 => Tone.Info, _ => rest };
    }

    /// <summary>Efecto de escritura.</summary>
    public static string Typed(string text, TimeSpan now, int milliseconds) =>
        Enabled ? text[..(int)(text.Length * Math.Clamp(now.TotalMilliseconds / milliseconds, 0, 1))] : text;

    /// <summary>Transición entre vistas: la pantalla aparece de arriba hacia abajo.</summary>
    public static List<Span[]> Reveal(List<Span[]> frame, TimeSpan now) =>
        frame.Take((int)Math.Ceiling(frame.Count * Ease(now, 220))).ToList();
}
