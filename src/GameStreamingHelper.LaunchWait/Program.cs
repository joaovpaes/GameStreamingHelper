using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Launcher;
using GameStreamingHelper.Application.Rescue;
using GameStreamingHelper.Infrastructure.Diagnostics;
using GameStreamingHelper.Infrastructure.Launcher;
using GameStreamingHelper.Infrastructure.Rescue;
using GameStreamingHelper.Infrastructure.Startup;
using GameStreamingHelper.Protocol;

// GameStreamingHelper.LaunchWait: the command of a Sunshine app, in place of the program itself
// (docs/adr/0062-porteiro-da-transmissao-playnite-ja-aberto.md).
//   GameStreamingHelper.LaunchWait.exe "<path>\Playnite.FullscreenApp.exe" [arguments of the program]
//   GameStreamingHelper.LaunchWait.exe --playnite [arguments of Playnite]      (it finds Playnite by itself: addendum 16)
//   GameStreamingHelper.LaunchWait.exe --rescue      (the rescue mode of the app, and Playnite after it if the person asks: ADR 0027, E13)
// Sunshine ends the stream when this process exits. It always exits 0.

// Disposed on the way out: the queue is written before the process ends.
using var log = new FileDiagnosticLog(FileDiagnosticLog.DefaultPath);
try
{
    if (args.Length == 0 || string.IsNullOrWhiteSpace(args[0]))
    {
        log.Write(DiagnosticLevel.Error, "launchWait", DiagnosticEvents.LaunchNoProgram, "ending: failed to start (no program given)");
        return 0;
    }

    string program = args[0];
    string[] arguments = args[1..];
    if (program == SunshineSetupContract.OpenRescue)
    {
        using var rescue = new WindowsRescueProgram(AppProgramNote.ForThisPerson().Find, AppContext.BaseDirectory);
        if (!await new RescueGate(rescue, log).RunAsync(CancellationToken.None).ConfigureAwait(false))
        {
            return 0;
        }

        program = SunshineSetupContract.OpenPlaynite;
        arguments = [];
    }

    if (program == SunshineSetupContract.OpenPlaynite)
    {
        if (WindowsPlayniteLocator.ForThisPerson().Find() is not { } found)
        {
            log.Write(DiagnosticLevel.Error, "launchWait", DiagnosticEvents.LaunchNoProgram, "ending: failed to start (Playnite not found)");
            return 0;
        }

        program = found;
    }

    // An application of Sunshine with no folder of its own begins in the one of its command: the gate's. What Playnite opens would inherit it,
    // and keep it in use.
    if (Path.IsPathFullyQualified(program)
        && File.Exists(program)
        && Path.TrimEndingDirectorySeparator(Environment.CurrentDirectory).Equals(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory), StringComparison.OrdinalIgnoreCase))
    {
        Environment.CurrentDirectory = Path.GetDirectoryName(program)!;
    }

    using var target = new WindowsLaunchWaitTarget(program, arguments);
    // Only the fullscreen Playnite is ever reopened (P7); any other program just gets the plain gate.
    bool playnite = target.Name.Equals(WindowsPlayniteLocator.ProgramName, StringComparison.OrdinalIgnoreCase);
    IPlayniteRestartProbe? restart = playnite
        ? new WindowsPlayniteRestartProbe(program, WindowsPlayniteRestartProbe.DefaultGameRecordPath, WindowsPlayniteRestartProbe.DefaultDesktopMarkPath)
        : null;
    IPlayniteSafeStart? safeStart = playnite
        ? new WindowsPlayniteSafeStart(program, WindowsPlayniteSafeStart.DefaultAppDataFolder)
        : null;
    using LaunchWaitRelease? release = playnite ? LaunchWaitRelease.TryCreate() : null;
    IStreamGroupReport? group = playnite ? new WindowsStreamGroupReport(StreamGroupFile.DefaultPath) : null;
    await new LaunchWaitService(target, log, TimeProvider.System, Task.Delay, restart, safeStart, release, group)
        .RunAsync(CancellationToken.None)
        .ConfigureAwait(false);
}
catch (Exception ex)
{
    // The edge of the program: whatever happens, record it and let Sunshine carry on.
    log.Write(DiagnosticLevel.Error, "launchWait", DiagnosticEvents.LaunchUnexpected, $"ending: unexpected {ex.GetType().Name}: {ex.Message}");
}

return 0;
