using System.Diagnostics;
using Spectre.Console;

namespace TecnmCli.Tui;

/// <summary>Avance de lo que tarda. Sin terminal (scripts, --json) imprime lo mismo de siempre.</summary>
internal static class ProgressDisplay
{
    /// <summary>Corre algo con un spinner; sin terminal, solo lo corre.</summary>
    public static T Busy<T>(string text, Func<T> work) =>
        Ui.Interactive ? NewSpinner().Start(Markup.Escape(text), _ => work()) : work();

    /// <summary>
    /// Repite ready hasta que se cumpla, se acabe el tiempo o giveUp diga que ya no tiene caso. Ctrl+C en el menú deja de esperar
    /// (OperationCanceledException); lo que se esperaba sigue su curso.
    /// </summary>
    public static bool WaitFor(string text, Func<bool> ready, TimeSpan timeout, TimeSpan every, Func<bool>? giveUp = null)
    {
        async Task<bool> Wait(Action<TimeSpan> tick)
        {
            var clock = Stopwatch.StartNew();
            while (!ready())
            {
                if (clock.Elapsed >= timeout || giveUp?.Invoke() == true) return false;
                tick(clock.Elapsed);
                await Task.Delay(every, OperationScope.Token);
            }
            return true;
        }

        if (Ui.Interactive)
            return NewSpinner().StartAsync(Markup.Escape(text), ctx => Wait(t =>
                ctx.Status($"{Markup.Escape(text)} [grey]{(int)t.TotalSeconds} s de {(int)timeout.TotalSeconds} s · Ctrl+C deja de esperar[/]"))).GetAwaiter().GetResult();

        Ui.Progress(text);
        var ok = Wait(_ => Ui.Progress(".")).GetAwaiter().GetResult();
        Ui.Progress("\n");
        return ok;
    }

    /// <summary>Pasos en orden con barra. run devuelve el error o null; se detiene en el primero que falla y lo devuelve.</summary>
    public static string? Steps(string title, IReadOnlyList<string> steps, Func<string, string?> run)
    {
        string? error = null;
        if (!Ui.Interactive)
        {
            foreach (var step in steps)
            {
                if ((error = run(step)) is not null) return error;
                Ui.Ok(step);
            }
            return null;
        }
        AnsiConsole.Progress().AutoClear(true)
            .Columns(new SpinnerColumn(Spinner.Known.Dots),
                new ProgressBarColumn { CompletedStyle = Theme.Style(Tone.Primary), FinishedStyle = Theme.Style(Tone.Success) },
                new PercentageColumn(), new TaskDescriptionColumn { Alignment = Justify.Left })
            .Start(ctx =>
            {
                var task = ctx.AddTask(Markup.Escape(title), maxValue: Math.Max(steps.Count, 1));
                foreach (var step in steps)
                {
                    task.Description = Markup.Escape(step);
                    if ((error = run(step)) is not null) return;
                    task.Increment(1);
                }
            });
        if (error is null) Ui.Ok($"{title}: {steps.Count} de {steps.Count}");
        return error;
    }

    private static Status NewSpinner() => AnsiConsole.Status().Spinner(Spinner.Known.Dots).SpinnerStyle(Theme.Style(Tone.Primary));
}
