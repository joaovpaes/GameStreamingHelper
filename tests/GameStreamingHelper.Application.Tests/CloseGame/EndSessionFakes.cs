using GameStreamingHelper.Application.Channel;
using GameStreamingHelper.Application.CloseGame;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Playnite;
using GameStreamingHelper.Application.Session;

namespace GameStreamingHelper.Application.Tests.CloseGame;

/// <summary>Playnite and the gate, for the tests of <see cref="EndSessionService"/>.</summary>
internal sealed class FakePlaynite : IEndSessionPlaynite
{
    private bool _running = true;

    public void NotRunning() => _running = false;

    public bool Gate { get; set; } = true;

    public bool Closes { get; set; } = true;

    public string? Failure { get; set; }

    public int Asked { get; private set; }

    public bool HearsRelease { get; set; } = true;

    public int Released { get; private set; }

    public bool ReleasedWhileRunning { get; private set; }

    public bool ReleaseGate()
    {
        Released++;
        ReleasedWhileRunning |= _running;
        return HearsRelease;
    }

    public bool GateRunning() => Gate;

    public bool PlayniteRunning() => _running;

    public string? RequestShutdown()
    {
        Asked++;
        _running = !Closes;
        return Failure;
    }
}

/// <summary>Whether Playnite still has a game open.</summary>
internal sealed class FakeSignal : IPlayniteGameReader
{
    public bool Open { get; set; }

    public bool GameIsOpen() => Open;

    /// <summary>Ending the session never asks which game: only whether one is open.</summary>
    public PlayniteGameRecord? GameThatMayBeOpen() => throw new NotSupportedException();

    public IDisposable Watch(Action changed) => throw new NotSupportedException();
}

/// <summary>What keeps the stream open, for the tests about the rest of "End session".</summary>
internal static class EndSessionFakes
{
    /// <summary>The gate does not say, and is told to go.</summary>
    public static StreamLeftovers NothingLeft(FakeGameEnvironment env, ICurrentSettingsProvider settings, LiveSessionOwner live, TimeProvider time) =>
        new(new SilentGroup(), new FakePlaynite(), env, settings, live, name => name, time, (_, _) => Task.CompletedTask, NullDiagnosticLog.Instance);

    private sealed class SilentGroup : IStreamGroup
    {
        public bool Ask() => false;

        public IReadOnlyList<StreamGroupMember>? Read() => null;
    }
}
