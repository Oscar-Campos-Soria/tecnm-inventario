namespace TecnmCli.Tui;

internal enum Health { Checking, Up, Off, Warning, Down }

/// <summary>Punto de estado. Nunca depende solo del color: cada estado tiene su símbolo.</summary>
internal static class StatusIndicator
{
    public static Span Dot(Health health, TimeSpan now, bool pulse = false) => health switch
    {
        Health.Checking => new Span(AnimationService.Spinner(now), Tone.Info),
        Health.Up => new Span("●", pulse && !AnimationService.Pulse(now) ? Tone.SuccessDim : Tone.Success),
        Health.Warning => new Span("▲", Tone.Warning),
        Health.Down => new Span("✗", Tone.Danger),
        _ => new Span("○", Tone.Muted),
    };

    public static Tone ValueTone(Health health) => health switch
    {
        Health.Warning => Tone.Warning,
        Health.Down => Tone.Danger,
        Health.Up => Tone.Text,
        _ => Tone.Muted,
    };
}
