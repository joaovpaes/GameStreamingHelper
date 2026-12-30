using GameStreamingHelper.Application.DesktopWindows;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Rescue;
using GameStreamingHelper.Application.Settings;
using GameStreamingHelper.Domain.Settings;
using GameStreamingHelper.Infrastructure.CloseGame;
using GameStreamingHelper.Infrastructure.DesktopWindows;
using GameStreamingHelper.Infrastructure.Launcher;
using GameStreamingHelper.Infrastructure.Session;

namespace GameStreamingHelper.App.Services;

/// <summary>What the screen of the rescue mode offers besides leaving, made of the pieces the app already uses.</summary>
internal static class RescueTools
{
    /// <summary>Before the PC goes back, which deletes both records.</summary>
    public static Task<RescueMemory> ReadMemoryAsync(CancellationToken cancellationToken) => RescueMemory.ReadAsync(
        new FileSessionSnapshotStore(FileSessionSnapshotStore.DefaultPath()), new FileSessionSnapshotStore(AppHost.PausedGamePath), cancellationToken);

    /// <summary>With the rules, the settings and the permission of the app.</summary>
    public static async Task<IStuckPrograms> ProgramsAsync(RescueMemory memory, bool isStreamWaiting, IDiagnosticLog log)
    {
        // With no stream known, everything that is open was there before: only what does not answer is offered, and it ends alone.
        var streamStart = memory.StreamStart ?? DateTimeOffset.UtcNow;
        var settings = await DiagnosticPackageCreator.ReadSettingsAsync(CancellationToken.None);
        var list = new WindowsDesktopWindowList();
        var windows = new WindowsGameWindowController();
        var processes = new WindowsProcessController();
        var actions = new WindowActionService(
            list,
            windows,
            processes,
            new CurrentSettingsHolder(settings ?? AppSettings.CreateDefault()),
            _ => Task.FromResult<DateTimeOffset?>(streamStart),
            new WindowsElevatedGameCloser(),
            log);
        return new StuckPrograms(list, windows, processes, actions, memory, mayEndPlaynite: isStreamWaiting, log);
    }

    public static Task WriteReportAsync() => DiagnosticPackageCreator.CreateAsync(null, "rescue mode", CancellationToken.None);
}
