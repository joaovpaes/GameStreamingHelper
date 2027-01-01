using GameStreamingHelper.Application.Channel;
using GameStreamingHelper.Application.CloseGame;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Launcher;
using GameStreamingHelper.Application.Pause;
using GameStreamingHelper.Application.Playnite;
using GameStreamingHelper.Application.Session;
using GameStreamingHelper.Application.Transitions;
using GameStreamingHelper.Domain.Session;

namespace GameStreamingHelper.Application.Tests.CloseGame;

/// <summary>Playnite's record, and the process search, for <see cref="QuitGameCloser"/>.</summary>
internal sealed class QuitFakes
{
    public FakeSource Source { get; } = new();

    public FakeSearch Search { get; } = new();

    public FakeLookup Lookup { get; } = new();

    public FakeCoverage Coverage { get; } = new();

    public void Record(string folder, int processId = 0) =>
        Source.Text = "{ \"schemaVersion\": 1, \"name\": \"Delta\", \"processId\": " + processId + ", \"installDirectory\": \""
            + folder.Replace("\\", "\\\\", StringComparison.Ordinal) + "\", \"startedAt\": \"2026-12-09T20:01:00Z\" }";

    public QuitGameCloser NewCloser(
        FakeGameEnvironment env, ICurrentSettingsProvider settings, LiveSessionOwner? live = null, TimeProvider? time = null, LeavingGameWait? leaving = null)
    {
        live ??= new LiveSessionOwner(NullDiagnosticLog.Instance);
        leaving ??= new LeavingGameWait(env, env, env, Search, settings, live, () => null, time ?? TimeProvider.System, NullDiagnosticLog.Instance);
        return new(
            new PauseTargetResolver(new GameNameResolver(Source, Lookup), Search, Coverage),
            env,
            env,
            env,
            settings,
            live,
            leaving,
            time);
    }

    /// <summary>Follows the game only until it leaves, for the tests about the round itself: what comes after it has its own (CE1).</summary>
    public static LeavingGameWait Leaving(FakeGameEnvironment env, ICurrentSettingsProvider settings, LiveSessionOwner live, TimeProvider time, FakeSearch? search = null)
    {
        var until = new UntilItLeaves(env);
        return new LeavingGameWait(env, until, until, search ?? new FakeSearch(), settings, live, () => null, time, NullDiagnosticLog.Instance);
    }

    private sealed class UntilItLeaves(FakeGameEnvironment env) : IProcessController, IElevatedGameCloser
    {
        public async Task<bool> WaitForExitAsync(ProcessIdentity process, TimeSpan timeout, CancellationToken cancellationToken)
        {
            while (env.Running.Contains(process))
            {
                await Task.Delay(TimeSpan.FromMilliseconds(5), cancellationToken).ConfigureAwait(false);
            }

            return true;
        }

        public IReadOnlyList<ProcessIdentity> FindByNames(IReadOnlyCollection<string> names) => throw new NotSupportedException();

        public bool RequestClose(ProcessIdentity process) => throw new NotSupportedException();

        public Task<bool> KillTreeAsync(ProcessIdentity process, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<ElevatedCloseAttempt> RunAsync(ElevatedCloseOperation operation, ProcessIdentity process, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<ElevatedCloseAttempt> SuspendAndFocusAsync(ProcessIdentity game, ProcessIdentity app, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    internal sealed class FakeSource : IPlayniteGameReader
    {
        public string? Text { get; set; }

        /// <summary>When set, the record is read only after the test lets it: for what looks for the game in another thread.</summary>
        public ManualResetEventSlim? Hold { get; set; }

        public PlayniteGameRecord? GameThatMayBeOpen()
        {
            Hold?.Wait(TimeSpan.FromSeconds(30));
            return PlayniteGameRecord.TryParse(Text);
        }

        /// <summary>Whoever looks for the game never asks whether a game is open: the one left behind counts too.</summary>
        public bool GameIsOpen() => throw new NotSupportedException();

        public IDisposable Watch(Action changed) => throw new NotSupportedException();
    }

    internal sealed class FakeLookup : IGameProcessLookup
    {
        public Dictionary<int, string> Running { get; } = [];

        public string? NameOfProcess(int processId, DateTimeOffset startedNoLaterThan) => Running.GetValueOrDefault(processId);

        public IReadOnlyList<string> ExecutablePathsOf(string processName) => [];
    }

    /// <summary>No window fills the screen, unless the test says so.</summary>
    internal sealed class FakeCoverage : IWindowCoverage
    {
        public HashSet<nint> Covering { get; } = [];

        public bool CoversItsMonitor(nint window) => Covering.Contains(window);

        public bool IsQuestion(nint window) => false;
    }

    internal sealed class FakeSearch : IGameProcessSearch
    {
        public List<FoundProcess> InFolder { get; } = [];

        public Dictionary<int, FoundProcess> ById { get; } = [];

        public FoundProcess? Find(int processId) => ById.GetValueOrDefault(processId);

        /// <summary>The folders asked about, in order.</summary>
        public List<string> Folders { get; } = [];

        public IReadOnlyList<FoundProcess> WindowedInFolder(string folder)
        {
            Folders.Add(folder);
            return InFolder;
        }

        public IReadOnlyList<FoundProcess> WindowedDescendantsOf(int processId) => [];

        public IReadOnlyList<FoundProcess> ByName(IReadOnlyList<string> processNames) => [];
    }
}
