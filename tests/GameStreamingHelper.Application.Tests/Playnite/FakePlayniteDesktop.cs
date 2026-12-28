using GameStreamingHelper.Application.Launcher;
using GameStreamingHelper.Application.Playnite;

namespace GameStreamingHelper.Application.Tests.Playnite;

/// <summary>The two Playnite programs, the gate's mark and Playnite's safe-start marker, as the test sets them.</summary>
internal sealed class FakePlayniteDesktop : IPlayniteDesktop
{
    public PlayniteDesktopMark? Mark { get; set; }

    public bool DesktopOpen { get; set; }

    public bool FullscreenOpen { get; set; }

    public string? StartFailure { get; set; }

    public SafeStartClearResult SafeStart { get; set; }

    public List<string> Started { get; } = [];

    /// <summary>What was done to Playnite, in order.</summary>
    public List<string> Calls { get; } = [];

    public PlayniteDesktopMark? ReadMark() => Mark;

    public void DeleteMark() => Mark = null;

    public bool DesktopRunning() => DesktopOpen;

    public bool FullscreenRunning() => FullscreenOpen;

    public SafeStartClearResult ClearSafeStart(string program)
    {
        Calls.Add("clear " + program);
        return SafeStart;
    }

    public string? Start(string program)
    {
        Calls.Add("start " + program);
        Started.Add(program);
        return StartFailure;
    }
}
