using GameStreamingHelper.Application.Components;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Health;
using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Application.Setup;

/// <summary>
/// Does what "Apply" says, each thing by the piece that already did it elsewhere, with one administrator prompt at most (P4;
/// docs/adr/0027-instalacao-completa-e-smart-wizard.md, decision of E5). What goes wrong does not stop the rest, except what needs it.
/// </summary>
/// <param name="components">Installs the programs.</param>
/// <param name="together">The installer <paramref name="components"/> uses for the whole PC, which can take the change in Sunshine along.</param>
/// <param name="sunshine">Changes Sunshine by itself, when there was no such installation.</param>
/// <param name="fix">The buttons of the Health screen: the extension and the log of Sunshine.</param>
/// <param name="startWithWindows">Makes the app open with Windows.</param>
/// <param name="streamOn">Whether there is a stream: nothing changes then (P1).</param>
/// <param name="timeProvider">The clock.</param>
/// <param name="log">The log.</param>
public sealed class SetupRunner(
    ComponentService components,
    TogetherInstaller together,
    SunshineSetupService sunshine,
    Func<HealthFix, CancellationToken, Task<HealthAnswer>> fix,
    Action startWithWindows,
    Func<bool> streamOn,
    TimeProvider timeProvider,
    IDiagnosticLog log)
{
    private const string Area = "app";
    private const string Skipped = "Assistant.Skipped";

    private static readonly TimeSpan _again = TimeSpan.FromMilliseconds(250);

    /// <param name="work">What to do.</param>
    /// <param name="seen">The files of Sunshine the changes came from; null when there was no Sunshine.</param>
    /// <param name="change">Changes the lines on the screen, which begin as <see cref="SetupLine.For"/> has them. From any thread.</param>
    /// <param name="cancellationToken">The app is closing.</param>
    public async Task RunAsync(
        SetupWork work, SunshineFiles? seen, Action<Func<SetupLine, SetupLine>> change, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(work);
        ArgumentNullException.ThrowIfNull(change);
        var run = new Run(work, seen, change);
        await InstallAsync(run, cancellationToken).ConfigureAwait(false);
        if (work.Sunshine.Count > 0)
        {
            await SetUpSunshineAsync(run, cancellationToken).ConfigureAwait(false);
        }

        foreach (var extension in work.Pieces.Where(piece => piece.Id == SetupPieces.Extension))
        {
            await FixAsync(run, extension.Work + "." + extension.Id, needs: ComponentId.Playnite, () => fix(HealthFix.InstallExtension, cancellationToken), cancellationToken)
                .ConfigureAwait(false);
        }

        if (work.Settings.Contains(SetupSettings.SunshineLog))
        {
            await FixAsync(run, nameof(SetupSettings.SunshineLog), needs: ComponentId.Sunshine, () => fix(HealthFix.UseSunshineLog, cancellationToken), cancellationToken)
                .ConfigureAwait(false);
        }

        if (work.Settings.Contains(SetupSettings.StartWithWindows))
        {
            await FixAsync(run, nameof(SetupSettings.StartWithWindows), needs: null, StartWithWindowsAsync, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task InstallAsync(Run run, CancellationToken cancellationToken)
    {
        if (run.Programs.Count == 0)
        {
            return;
        }

        // The card of the General screen may be busy with them.
        while (components.IsBusy)
        {
            await Task.Delay(_again, timeProvider, cancellationToken).ConfigureAwait(false);
        }

        void Follow() => run.Change(line => Now(line, isOver: false));
        components.Changed += Follow;
        try
        {
            together.TakeAlong(run.Seen, () => WithPlaynite(run), controllerWaits: run.Programs.Contains(ComponentId.ViGEmBus));
            await components.InstallAsync(run.Programs, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            components.Changed -= Follow;
        }

        run.Change(line => Now(line, isOver: true));
    }

    private SetupLine Now(SetupLine line, bool isOver)
    {
        if (line.Program is { } program)
        {
            return line.With(components.All.First(state => state.Id == program.Id), isOver);
        }

        // The administrator is at work, and Sunshine is part of it.
        bool isWithThem = components.All.Any(state => state.Step == ComponentStep.Installing && ApprovedComponents.Of(state.Id).ForAllUsers);
        return line.Task == SetupLine.Sunshine && isWithThem ? line with { Status = SetupLineStatus.Working, Note = "SunshineSetup.Busy" } : line;
    }

    private async Task SetUpSunshineAsync(Run run, CancellationToken cancellationToken)
    {
        (bool wentAlong, var result) = together.TakeAnswer();
        var parts = WithPlaynite(run) & ~(IsAskedAndMissing(run, ComponentId.ViGEmBus) ? SunshineParts.Controller : SunshineParts.None);
        SunshineAnswer answer;
        if (result is not null)
        {
            answer = sunshine.Answered(result);
        }
        else if (wentAlong || run.Seen is not { } seen || parts == SunshineParts.None)
        {
            run.Show(SetupLine.Sunshine, SetupLineStatus.Skipped, Skipped);
            return;
        }
        else
        {
            run.Show(SetupLine.Sunshine, SetupLineStatus.Working, "SunshineSetup.Busy");
            answer = await ApplyAsync(seen, parts, cancellationToken).ConfigureAwait(false);
        }

        run.Show(SetupLine.Sunshine, answer == SunshineAnswer.Applied ? SetupLineStatus.Done : SetupLineStatus.Failed, "SunshineSetup.Answer." + answer);
    }

    private async Task<SunshineAnswer> ApplyAsync(SunshineFiles seen, SunshineParts parts, CancellationToken cancellationToken)
    {
        while (true)
        {
            // Null while its card looks at the files.
            if (await sunshine.ApplyAsync(seen, parts, cancellationToken).ConfigureAwait(false) is { } answer)
            {
                return answer;
            }

            await Task.Delay(_again, timeProvider, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>A small thing, done by the app itself.</summary>
    private async Task FixAsync(Run run, string task, ComponentId? needs, Func<Task<HealthAnswer>> work, CancellationToken cancellationToken)
    {
        if (needs is { } program && IsAskedAndMissing(run, program))
        {
            run.Show(task, SetupLineStatus.Skipped, Skipped);
            return;
        }

        run.Show(task, SetupLineStatus.Working, null);
        var answer = HealthAnswer.StreamOn;
        if (!streamOn())
        {
            try
            {
                answer = await work().ConfigureAwait(false);
                log.Write(DiagnosticLevel.Info, Area, DiagnosticEvents.Setup, $"assistant: {task} ended ({answer})");
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                // Any kind: the rest still has to be done. No message: it can carry a folder of the person (P11).
                log.Write(DiagnosticLevel.Warning, Area, DiagnosticEvents.Setup, $"assistant: {task} failed: {ex.GetType().Name}");
                answer = HealthAnswer.Failed;
            }
        }

        run.Show(task, answer == HealthAnswer.None ? SetupLineStatus.Done : SetupLineStatus.Failed, answer == HealthAnswer.None ? null : "Health.Answer." + answer);
    }

    private Task<HealthAnswer> StartWithWindowsAsync()
    {
        startWithWindows();
        return Task.FromResult(HealthAnswer.None);
    }

    /// <summary>What was chosen, without the application that would open a Playnite that did not install.</summary>
    private SunshineParts WithPlaynite(Run run) =>
        IsAskedAndMissing(run, ComponentId.Playnite) ? run.Work.Parts & ~(SunshineParts.App | SunshineCovers.OfPlaynite) : run.Work.Parts;

    private bool IsAskedAndMissing(Run run, ComponentId id) =>
        run.Programs.Contains(id) && components.All.First(state => state.Id == id).Standing == Domain.Components.ComponentStanding.Missing;

    /// <summary>One click of "Apply".</summary>
    private sealed record Run(SetupWork Work, SunshineFiles? Seen, Action<Func<SetupLine, SetupLine>> Change)
    {
        public IReadOnlyList<ComponentId> Programs { get; } = [.. Work.Pieces.Select(piece => piece.Program).OfType<ComponentState>().Select(program => program.Id)];

        public void Show(string task, SetupLineStatus status, string? note) =>
            Change(line => line.Task == task ? line with { Status = status, Note = note } : line);
    }
}
