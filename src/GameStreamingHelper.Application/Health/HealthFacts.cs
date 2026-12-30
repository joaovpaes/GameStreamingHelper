using GameStreamingHelper.Application.CloseGame;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Playnite;
using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Domain.Components;
using GameStreamingHelper.Domain.Monitoring;

namespace GameStreamingHelper.Application.Health;

/// <summary>What was found on the PC, for <see cref="HealthRule"/>. Null: it could not be read, except for the programs, where it is "not here".</summary>
public sealed record HealthFacts
{
    public InstalledComponent? Sunshine { get; init; }

    public InstalledComponent? ViGEmBus { get; init; }

    public InstalledComponent? Playnite { get; init; }

    public InstalledComponent? Rtss { get; init; }

    public bool? IsSunshineRunning { get; init; }

    /// <summary>What would change in Sunshine.</summary>
    public SunshineSetupState? SunshineSetup { get; init; }

    public bool IsTriggerGone { get; init; }

    public SunshineLogFacts? Log { get; init; }

    /// <summary>The encoder Sunshine says it uses, by its own name for it.</summary>
    public string? Encoder { get; init; }

    public bool HasOldViGEmBusUpdater { get; init; }

    public PlayniteOwnFacts? PlayniteNow { get; init; }

    public PlayniteExtensionState? Extension { get; init; }

    /// <summary>Some profile limits the frames: only then does the app need RTSS.</summary>
    public bool UsesFpsLimit { get; init; }

    public RtssFacts? RtssNow { get; init; }

    public ElevatedCloseSetupState? Administrator { get; init; }

    public IReadOnlyList<GpuFacts>? Gpus { get; init; }

    public IReadOnlyList<MonitorFacts>? Monitors { get; init; }

    public int? WindowsBuild { get; init; }
}

/// <summary>The log of Sunshine.</summary>
/// <param name="IsSet">The app was told where it is.</param>
/// <param name="IsThere">There is a file at that place.</param>
/// <param name="CanFind">The app knows of another place, where Sunshine writes one now.</param>
/// <param name="Level">Whether it says enough.</param>
public sealed record SunshineLogFacts(bool IsSet, bool IsThere, bool CanFind, LogLevelVerdict Level);

/// <summary>What Playnite wrote down about itself. Null: it could not be read.</summary>
/// <param name="IsSetUp">Its first setup was finished.</param>
/// <param name="TakesController">Its full screen obeys the controller.</param>
public sealed record PlayniteOwnFacts(bool? IsSetUp, bool? TakesController);

/// <summary>RTSS right now.</summary>
/// <param name="CanStart">The app can open it.</param>
/// <param name="CanWrite">This account can change its global profile; null when it has none yet.</param>
public sealed record RtssFacts(bool IsRunning, bool CanStart, bool? CanWrite);
