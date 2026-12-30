using GameStreamingHelper.Application.CloseGame;
using GameStreamingHelper.Application.DesktopWindows;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Launcher;
using GameStreamingHelper.Domain.Session;

namespace GameStreamingHelper.Application.Rescue;

/// <summary>Why the rescue mode offers to close a program, as the end of the UI string <c>Rescue.Why.&lt;Why&gt;</c>.</summary>
public enum StuckReason
{
    NotResponding,

    /// <summary>The game that the stuck app had frozen.</summary>
    WasFrozen,
    OpenedInTheStream,
}

/// <summary>A program the person can close from the rescue mode.</summary>
/// <param name="Window">Its window, with the title that names it on the screen and never in the log.</param>
/// <param name="Reason">Why it is there.</param>
public sealed record StuckProgram(DesktopWindow Window, StuckReason Reason);

/// <summary>The programs the rescue mode offers to close, and closing one.</summary>
public interface IStuckPrograms
{
    Task<IReadOnlyList<StuckProgram>> FindAsync(CancellationToken cancellationToken);

    /// <summary>The person chose it by name and knows that what was not saved is lost.</summary>
    Task<WindowActionStatus> CloseAsync(StuckProgram program, CancellationToken cancellationToken);
}

/// <summary>
/// What may be stuck after a stream (docs/adr/0027-instalacao-completa-e-smart-wizard.md, decision of E13): what the stream opened, the game
/// that was frozen and what stopped answering. The rules of the Windows screen of the overlay (<see cref="WindowActionPolicy"/>) hold here
/// too: Windows, Sunshine, this app and the protected names are never offered. Playnite is, but only when it does not answer and no stream
/// of its own would end with it.
/// </summary>
/// <param name="list">The windows on the desktop.</param>
/// <param name="windows">Ends Playnite alone: the game and the stores it opened stay.</param>
/// <param name="processes">Waits for a program that was asked to close.</param>
/// <param name="actions">Closes and ends, with the rules checked again.</param>
/// <param name="memory">What was known of the stream before it was undone.</param>
/// <param name="mayEndPlaynite">The stream on now is the one of the rescue mode.</param>
/// <param name="log">Names of programs only.</param>
public sealed class StuckPrograms(
    IDesktopWindowList list,
    IGameWindowController windows,
    IProcessController processes,
    WindowActionService actions,
    RescueMemory memory,
    bool mayEndPlaynite,
    IDiagnosticLog log) : IStuckPrograms
{
    /// <summary>How long a program that answers has to close by itself.</summary>
    public static TimeSpan CloseWait { get; } = TimeSpan.FromSeconds(5);

    public async Task<IReadOnlyList<StuckProgram>> FindAsync(CancellationToken cancellationToken)
    {
        WindowRules rules = await actions.ReadRulesAsync(cancellationToken).ConfigureAwait(false);

        // One line for each program: ending it closes all of its windows. The newest first: Playnite opens the store, and the store the game.
        return
        [
            .. list.List()
                .Select(window => ReasonOf(window, rules) is { } reason ? new StuckProgram(window, reason) : null)
                .OfType<StuckProgram>()
                .DistinctBy(program => program.Window.Process)
                .OrderBy(program => program.Reason)
                .ThenByDescending(program => program.Window.Process!.StartedAt),
        ];
    }

    public async Task<WindowActionStatus> CloseAsync(StuckProgram program, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(program);
        DesktopWindow window = program.Window;
        if (window.Process is { } process && IsPlaynite(window, await actions.ReadRulesAsync(cancellationToken).ConfigureAwait(false)))
        {
            return await EndPlayniteAsync(window, process, cancellationToken).ConfigureAwait(false);
        }

        // One that runs as administrator is ended at once: asking it takes the scheduled task, and so does ending it.
        if (program.Reason != StuckReason.NotResponding && !window.Elevated)
        {
            WindowActionOutcome asked = await actions.CloseAsync(window, cancellationToken).ConfigureAwait(false);
            if (asked.Status == WindowActionStatus.Gone
                || (asked.Status == WindowActionStatus.Requested
                    && await processes.WaitForExitAsync(window.Process!, CloseWait, cancellationToken).ConfigureAwait(false)))
            {
                return WindowActionStatus.Gone;
            }
        }

        return (await actions.EndAsync(window, cancellationToken).ConfigureAwait(false)).Status;
    }

    private StuckReason? ReasonOf(DesktopWindow window, WindowRules rules)
    {
        if (IsPlaynite(window, rules))
        {
            return window.NotResponding && mayEndPlaynite ? StuckReason.NotResponding : null;
        }

        if (WindowActionPolicy.Check(WindowAction.End, window, rules) != WindowActionBlock.None)
        {
            return null;
        }

        WindowTags tags = WindowActionPolicy.Tags(window, rules);
        return WindowRowLook.Of(window, tags, memory.FrozenGame).Frozen ? StuckReason.WasFrozen
            : window.NotResponding ? StuckReason.NotResponding
            : memory.StreamStart is not null && !tags.HasFlag(WindowTags.StartedBeforeSession) ? StuckReason.OpenedInTheStream
            : null;
    }

    private static bool IsPlaynite(DesktopWindow window, WindowRules rules) =>
        window.Process is { } process
        && CloseGameProtection.CheckName(process.Name, rules.Settings) == CloseGameProtectionReason.Launcher;

    private async Task<WindowActionStatus> EndPlayniteAsync(DesktopWindow window, ProcessIdentity process, CancellationToken cancellationToken)
    {
        // It may have come back to life while the question was on the screen.
        if (!mayEndPlaynite || !list.List().Any(now => now.Handle == window.Handle && now.Process == process && now.NotResponding))
        {
            log.Write(DiagnosticLevel.Info, RescueRunner.Area, DiagnosticEvents.Rescue, "'" + process.Name + "' not touched: it answers again, or is gone");
            return WindowActionStatus.Gone;
        }

        bool isGone = await windows.KillProcessAsync(process, cancellationToken).ConfigureAwait(false);
        log.Write(
            isGone ? DiagnosticLevel.Info : DiagnosticLevel.Warning,
            RescueRunner.Area,
            isGone ? DiagnosticEvents.Rescue : DiagnosticEvents.RescueFailed,
            isGone ? "ended '" + process.Name + "', which did not answer" : "could not end '" + process.Name + "'");
        return isGone ? WindowActionStatus.Ended : WindowActionStatus.Failed;
    }
}
