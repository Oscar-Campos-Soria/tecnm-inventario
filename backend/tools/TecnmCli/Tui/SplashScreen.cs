using System.Diagnostics;

namespace TecnmCli.Tui;

/// <summary>
/// Pantalla de inicio. Los módulos que muestra son consultas reales que el dashboard necesita de todos modos;
/// cualquier tecla la salta y, si algo tarda, el dashboard abre sin esperarlo.
/// </summary>
internal static class SplashScreen
{
    private static readonly TimeSpan Least = TimeSpan.FromMilliseconds(1100);
    private static readonly TimeSpan Most = TimeSpan.FromSeconds(6);

    /// <summary>Devuelve el estado si alcanzó a consultarse, para que el dashboard abra con él.</summary>
    public static StatusInfo? Show(Deployment d, AppInfo app) => AnimationService.Enabled ? ShowAsync(d, app).GetAwaiter().GetResult() : null;

    private static async Task<StatusInfo?> ShowAsync(Deployment d, AppInfo app)
    {
        var status = Task.Run(() => d.GetStatus());
        (string Name, Task<bool> Check)[] modules =
        [
            ("Configuración", Task.Run(() => d.IsInstalled)),
            ("Docker", Task.Run(Deployment.DockerAvailable)),
            ("Servicios y respaldos", status.ContinueWith(t => t.IsCompletedSuccessfully && t.Result.Healthy, TaskScheduler.Default)),
        ];
        using var terminal = new Terminal();
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed < Most && (clock.Elapsed < Least || !modules.All(m => m.Check.IsCompleted)))
        {
            terminal.Draw((width, height) => Frame(app, modules.Select(m => (m.Name,
                !m.Check.IsCompleted ? Health.Checking : m.Check is { IsCompletedSuccessfully: true, Result: true } ? Health.Up : Health.Warning)).ToList(),
                width, height, clock.Elapsed));
            if (await terminal.KeyAsync(AnimationService.Tick) is not null) break;
        }
        return status.IsCompletedSuccessfully ? status.Result : null;
    }

    public static List<Span[]> Frame(AppInfo app, IReadOnlyList<(string Name, Health Health)> modules, int width, int height, TimeSpan now)
    {
        var usable = Math.Max(width - 1, 1);
        var big = usable >= AppHeader.BigWidth && height >= 14;
        List<Span[]> lines =
        [
            .. AppHeader.Lines(app, big ? HeaderSize.Big : HeaderSize.Tiny, now).Take(big ? 6 : 1),
            [],
            [new Span($" {AnimationService.Typed(AppInfo.Name, now, 700)}", Tone.Strong)],
            [new Span($" v{app.Version}", Tone.Muted)],
            [],
            .. modules.Select(m => (Span[])[new Span(" "), StatusIndicator.Dot(m.Health, now), new Span($" {m.Name}", Tone.Muted)]),
        ];
        var left = new string(' ', Math.Max((usable - AppHeader.BigWidth) / 2, 0));
        return Enumerable.Repeat(Array.Empty<Span>(), Math.Max((height - lines.Count) / 2, 0))
            .Concat(lines.Select(l => Lines.Clip([new Span(left), .. l], usable))).Take(Math.Max(height, 1)).ToList();
    }
}
