using System.IO;
using GameStreamingHelper.Application.Audio;
using GameStreamingHelper.Application.Channel;
using GameStreamingHelper.Application.CloseGame;
using GameStreamingHelper.Application.Controller;
using GameStreamingHelper.Application.Devices;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Features;
using GameStreamingHelper.Application.Launcher;
using GameStreamingHelper.Application.Monitoring;
using GameStreamingHelper.Application.Overlay;
using GameStreamingHelper.Application.Pause;
using GameStreamingHelper.Application.Playnite;
using GameStreamingHelper.Application.Programs;
using GameStreamingHelper.Application.Rescue;
using GameStreamingHelper.Application.Session;
using GameStreamingHelper.Application.Settings;
using GameStreamingHelper.Application.Transitions;
using GameStreamingHelper.Domain.Features;
using GameStreamingHelper.Domain.Monitoring;
using GameStreamingHelper.Domain.Settings;
using GameStreamingHelper.Infrastructure.Channel;
using GameStreamingHelper.Infrastructure.CloseGame;
using GameStreamingHelper.Infrastructure.Controller;
using GameStreamingHelper.Infrastructure.Diagnostics;
using GameStreamingHelper.Infrastructure.Display;
using GameStreamingHelper.Infrastructure.Overlay;
using GameStreamingHelper.Infrastructure.Session;
using GameStreamingHelper.Infrastructure.Settings;
using Microsoft.Extensions.DependencyInjection;

namespace GameStreamingHelper.App.Services;

/// <summary>
/// The composition root: takes the real modules, orchestrator, pipe channel and log
/// monitor and keeps them running for the life of the app (docs/adr/0006-hospedagem-do-app.md).
/// Order matters at startup: settings first, then recovery of a session a previous run
/// left behind, and only then the pipe — so a client connecting during recovery never
/// races with it.
/// The list of the pieces is in <c>AppServices.cs</c>; this file starts them, in order. What stays on while the app is open is in
/// <c>AppHost.Running.cs</c>; what the overlay asks for, in <c>AppHost.Overlay.cs</c>; the curtain, in <c>AppHost.Curtain.cs</c>; the
/// files, in <c>AppHost.Files.cs</c>.
/// </summary>
internal sealed partial class AppHost : IAsyncDisposable, ICrashRecoveryTarget, IOverlayServices
{
    private readonly CancellationTokenSource _stopping = new();
    private readonly SemaphoreSlim _updateGate = new(1, 1);
    private readonly ServiceProvider _services;
    private readonly AppPaths _paths;
    private readonly IDiagnosticLog _diagnosticLog;
    private readonly ISessionSnapshotStore _store;
    private readonly IGameWindowController _gameWindows;
    private readonly IPlayniteGameReader _playniteGame;
    private readonly TriggerChannelHandler _handler;
    private readonly IEndSessionPlaynite _gate;
    private readonly IRtssOsd _rtssOsd;
    private readonly SessionCursor _sessionCursor;

    private AppHost(ServiceProvider services, IReadOnlyList<string> startupProblems)
    {
        _services = services;
        StartupProblems = startupProblems;
        _paths = Piece<AppPaths>();
        _diagnosticLog = Piece<IDiagnosticLog>();
        _store = Piece<ISessionSnapshotStore>();
        _gameWindows = Piece<IGameWindowController>();
        _playniteGame = Piece<IPlayniteGameReader>();
        _gate = Piece<IEndSessionPlaynite>();
        _rtssOsd = Piece<IRtssOsd>();
        _sessionCursor = Piece<SessionCursor>();
        Settings = Piece<CurrentSettingsHolder>();
        Status = Piece<SessionStatusReader>();
        Live = Piece<LiveSessionOwner>();
        GameNames = Piece<GameNameResolver>();
        GameTargets = Piece<PauseTargetResolver>();
        Pause = Piece<GamePauseService>();
        LeavingGame = Piece<LeavingGameWait>();
        EndSession = services.GetService<EndSessionService>();
        NowPlaying = Piece<NowPlayingReader>();
        PlayniteMuteNote = Piece<IPlayniteMuteNote>();
        FixedPrograms = Piece<FixedProgramsService>();
        MissingTrigger = Piece<MissingTriggerWatch>();
        VirtualGamepad = Piece<VirtualGamepadCheck>();
        Devices = Piece<DeviceRegistry>();
        NewDevice = Piece<NewDeviceOffer>();
        StreamDisplay = services.GetService<PrimaryDisplayModule>();
        SessionCovers = services.GetService<SessionBackdropModule>() is { } backdrop
            ? [Piece<HideTaskbarModule>(), backdrop, Piece<HideCursorModule>()]
            : [Piece<HideTaskbarModule>(), Piece<HideCursorModule>()];
        _handler = Piece<TriggerChannelHandler>();
        FollowStreams();
    }

    /// <summary>What has to know that a stream began or ended.</summary>
    private void FollowStreams()
    {
        _handler.StreamQuitAnswered += CountStreamEnd;
        NewDevice.Follow(_handler);
        var costSampler = Piece<CostSampler>();
        _handler.SessionStartApplied += costSampler.Start;
        _handler.SessionStartApplied += () => Fire(Task.Run(() => WarmUpElevatedTask(_diagnosticLog)), "overlay", "warm up the administrator task");

        // E25c: only reads Windows' rule and writes it in the log (P8: detecting never changes).
        _handler.SessionStartApplied += Piece<GameDoNotDisturbReport>().Write;
        _handler.SessionEndAnswered += costSampler.Stop;
        _handler.SessionEndAnswered += Piece<SpareMemory>().StreamEnded;

        // T1: the session report, written off the channel's thread so the end of a session never waits for it.
        _handler.SessionEndAnswered += () => Fire(Task.Run(() => SessionReportFile.TryWrite(FileDiagnosticLog.DefaultPath)), "diagnostics", "write the session report");
    }

    /// <summary>A piece of the list in <see cref="AppServices"/>; the same one every time.</summary>
    private T Piece<T>()
        where T : notnull => _services.GetRequiredService<T>();

    /// <summary>Changes the main screen, and nothing else, with a file of its own for the way back (E5g).</summary>
    private SessionOrchestrator ScreenTrialSession => _services.GetRequiredKeyedService<SessionOrchestrator>(AppServices.ScreenTrial);

    public CurrentSettingsHolder Settings { get; }

    /// <summary>The name Playnite shows for a game, from the extension's file, for alerts and
    /// questions (docs/adr/0022-nome-do-jogo-pela-extensao-do-playnite.md). Display only.</summary>
    public GameNameResolver GameNames { get; }

    /// <summary>Finds the game Playnite points at, for "Close the game" in the overlay (E19c-2).</summary>
    public PauseTargetResolver GameTargets { get; }

    /// <summary>What the app knows of the stream in progress and what it shows over it: the curtain, the overlay and the
    /// notices tell it and ask it, never one another (docs/adr/0069-um-so-dono-do-estado-da-sessao.md).</summary>
    public LiveSessionOwner Live { get; }

    /// <summary>The devices that have connected, for the Devices screen.</summary>
    public DeviceRegistry Devices { get; }

    /// <summary>The offer of a profile to the device of the stream (E26), for the overlay.</summary>
    public NewDeviceOffer NewDevice { get; }

    public SessionStatusReader Status { get; }

    /// <summary>Keeps the Trigger and the gate in the folder no update touches (ADR 0028, E4a).</summary>
    internal FixedProgramsService FixedPrograms { get; }

    /// <summary>Whether the Trigger Sunshine runs is still there
    /// (docs/adr/0061-auxiliar-elevado-separado-do-trigger.md, section 3).</summary>
    public MissingTriggerWatch MissingTrigger { get; }

    /// <summary>Whether Sunshine creates the controller the overlay reads (ADR 0042, CT1).</summary>
    public VirtualGamepadCheck VirtualGamepad { get; }

    /// <summary>Pauses the game while the overlay is open and makes sure it runs again
    /// (docs/adr/0019-pausar-o-jogo-e-combos-menos-intrusivos.md).</summary>
    public GamePauseService Pause { get; }

    /// <summary>The note that proves this app muted Playnite (ADR 0063); the overlay reads it for its chip.</summary>
    public IPlayniteMuteNote PlayniteMuteNote { get; }

    /// <summary>The open game for the card of the overlay's home screen (E27a).</summary>
    public NowPlayingReader NowPlaying { get; }

    /// <summary>"End session" of the overlay (I43a, ADR 0068); null in the offline host.</summary>
    internal EndSessionService? EndSession { get; }

    /// <summary>Follows a game that was asked to close, and ends it when it is stuck (CE1).</summary>
    internal LeavingGameWait LeavingGame { get; }

    /// <summary>What the on-screen alert of the close-game combo should show (held, cancelled,
    /// result). Fed from the controller thread; <see cref="CloseGameAlertHost"/> draws it.</summary>
    public CloseGameAlertModel CloseGameAlert { get; } = new();

    /// <summary>Pays, when a stream starts, the first use of the Task Scheduler that the first pause of an
    /// administrator game would otherwise pay (D-OVERLAY-PRIMEIRA-ABERTURA).</summary>
    private static void WarmUpElevatedTask(IDiagnosticLog log)
    {
        long started = System.Diagnostics.Stopwatch.GetTimestamp();
        WindowsElevatedGameCloser.WarmUp();
        int ms = (int)System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        log.Write(
            DiagnosticLevel.Info,
            "overlay",
            DiagnosticEvents.OverlayWarmUp,
            string.Create(System.Globalization.CultureInfo.InvariantCulture, $"administrator task read ahead of the first pause in {ms} ms"));
    }

    /// <summary>Starts work no one waits for (a button handler) and logs a failure (M13c).</summary>
    internal void Fire(Task task, string area, string what) => task.Observe(_diagnosticLog, area, what);

    /// <summary>Writes a line to the app log, for the parts of the UI that have something to
    /// say about a stream (the overlay's focus, for one).</summary>
    public void Log(DiagnosticLevel level, string source, string message) =>
        _diagnosticLog.Write(level, source, message);

    public void Log(DiagnosticLevel level, string source, DiagnosticEvent logEvent, string message) =>
        _diagnosticLog.Write(level, source, logEvent, message);

    /// <summary>The controller reader, shared by the watcher and the Controller screen.</summary>
    public IGamepadReader GamepadReader { get; internal set; } = new XInputGamepadReader();

    /// <summary>The snapshot store, for the <c>--ui-test</c> scenario that stands a stream up.</summary>
    internal ISessionSnapshotStore SnapshotStore => _store;

    /// <summary>Sends the keys of the overlay's shortcuts (docs/adr/0015-overlay-pelo-controle.md, PR H).</summary>
    public IKeyboardSender KeyboardSender { get; } = new WindowsKeyboardSender();

    /// <summary>Why settings.json was ignored in favour of defaults, or why a leftover
    /// session could not be put back. Empty when everything went well.</summary>
    public IReadOnlyList<string> StartupProblems { get; }

    /// <summary>What is wrong with settings.json, in words for the panel.</summary>
    public IReadOnlyList<UserNotice> SettingsNotices { get; private init; } = [];

    /// <summary>What the restore at startup could not do, in words for the panel.</summary>
    public IReadOnlyList<UserNotice> RestoreNotices { get; private init; } = [];

    /// <summary>What the Sunshine log level looks like, judged when the log reader starts.
    /// <see cref="LogLevelVerdict.Insufficient"/> means /cancel and /resume would never
    /// show up; the app only says so, it never edits Sunshine's configuration.</summary>
    public LogLevelVerdict LogLevel { get; private set; } = LogLevelVerdict.Unknown;

    /// <summary>The host of the UI tests (E37a, ADR 0048): fake settings given by the test, every file under
    /// <paramref name="folder"/>, and nothing that listens or watches (no pipe, no log reader, no controller, no
    /// audio), no modules (nothing is applied to the PC) and no recovery of a session left behind. The user's own
    /// settings.json, snapshot and devices list are never read or written.</summary>
    internal static Task<AppHost> StartOfflineAsync(AppSettings settings, string folder, IDiagnosticLog? diagnosticLog = null) =>
        BuildAsync(
            diagnosticLog ?? new NullDiagnosticLog(),
            uiTestGamepad: null,
            new AppPaths(
                Path.Combine(folder, "settings.json"),
                Path.Combine(folder, "session.json"),
                Path.Combine(folder, "paused.json"),
                Path.Combine(folder, "devices.json")),
            settings,
            CancellationToken.None);

    /// <param name="diagnosticLog">The app log, created by the app before anything else so the
    /// crash guard can write to it even when this start fails.</param>
    /// <param name="backdrop">The black session backdrop's window (E25b); without it the session has no backdrop.</param>
    public static Task<AppHost> StartAsync(IDiagnosticLog diagnosticLog, CancellationToken cancellationToken, IGamepadReader? uiTestGamepad = null, ISessionBackdrop? backdrop = null) =>
        BuildAsync(
            diagnosticLog,
            uiTestGamepad,
            UserPaths,
            offlineSettings: null,
            cancellationToken,
            backdrop);

    /// <summary>Undoes what a stream left on the PC, as every start does, and starts nothing else: the app is being uninstalled
    /// (docs/adr/0028-instalador-e-atualizacao-com-velopack.md, section 4), or the rescue mode took its place. True when all of it went
    /// back.</summary>
    /// <param name="progress">Told of each part; only the rescue mode listens (docs/adr/0027-instalacao-completa-e-smart-wizard.md, E13).</param>
    /// <param name="keepsPlaynite">Playnite, which the session would close, stays open.</param>
    internal static async Task<bool> PutPcBackAsync(
        IDiagnosticLog diagnosticLog, CancellationToken cancellationToken, IPcBackProgress? progress = null, bool keepsPlaynite = false)
    {
        var host = await BuildAsync(
            diagnosticLog,
            uiTestGamepad: null,
            UserPaths,
            offlineSettings: null,
            cancellationToken,
            new GoneBackdrop(),
            restoreOnly: true,
            progress,
            keepsPlaynite).ConfigureAwait(false);
        await host.DisposeAsync().ConfigureAwait(false);
        return host.RestoreNotices.Count == 0;
    }

    /// <summary>The black window went away with the app that had it.</summary>
    private sealed class GoneBackdrop : ISessionBackdrop
    {
        public Task ShowAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<bool> HideAsync(CancellationToken cancellationToken) => Task.FromResult(false);
    }

    /// <param name="offlineSettings">Set only by <see cref="StartOfflineAsync"/>: the settings to use instead of the
    /// file, and the sign for "offline".</param>
    /// <param name="restoreOnly">Set only by <see cref="PutPcBackAsync"/>: nothing is left listening or watching.</param>
    /// <param name="progress">Told as what a stream left is undone.</param>
    /// <param name="keepsPlaynite">What a stream left is undone, but Playnite stays open.</param>
    private static async Task<AppHost> BuildAsync(
        IDiagnosticLog diagnosticLog,
        IGamepadReader? uiTestGamepad,
        AppPaths paths,
        AppSettings? offlineSettings,
        CancellationToken cancellationToken,
        ISessionBackdrop? backdrop = null,
        bool restoreOnly = false,
        IPcBackProgress? progress = null,
        bool keepsPlaynite = false)
    {
        bool offline = offlineSettings is not null;
        List<string> problems = [];
        List<UserNotice> settingsNotices = [];
        var settingsService = new SettingsService(new FileSettingsFileStore());
        var settings = new CurrentSettingsHolder(
            offlineSettings ?? await ReadSettingsAsync(settingsService, paths.Settings, problems, settingsNotices, cancellationToken).ConfigureAwait(false));

        // M19: the event code in each line follows the "diagnostics.eventIds" switch, read at every write.
        if (diagnosticLog is FileDiagnosticLog fileLog)
        {
            var eventIdFlags = new FeatureFlags(settings);
            fileLog.EventIdsEnabled = () => eventIdFlags.IsEnabled(FeatureCatalog.EventIdsKey);
        }

        diagnosticLog.Write(
            DiagnosticLevel.Info,
            "app",
            DiagnosticEvents.AppStarted,
            string.Create(
                System.Globalization.CultureInfo.InvariantCulture,
                $"started: version {AppVersion}, OS {Environment.OSVersion.Version}, {settings.Current.Profiles.Count} profile(s), log path set: {!string.IsNullOrWhiteSpace(settings.Current.SunshineLogPath)}"));
        foreach (string problem in problems)
        {
            diagnosticLog.Write(DiagnosticLevel.Warning, "app", DiagnosticEvents.AppStartupProblem, "startup problem: " + problem);
        }

        var services = AppServices.Build(paths, settings, settingsService, diagnosticLog, backdrop, offline);

        // A game left paused by a crash or a forced exit runs again before anything else: a window that does not answer
        // can hold up the change of the screen (E13).
        var resumed = await services.GetRequiredService<GamePauseService>()
            .ResumeAsync("found paused when the app started", cancellationToken).ConfigureAwait(false);
        progress?.Resumed(resumed);

        // A session left behind by a crash or a reboot is put back before anything can
        // start a new one. The status reader then shows whatever could not be undone.
        var orchestrator = services.GetRequiredService<SessionOrchestrator>();
        var restore = await (keepsPlaynite
            ? orchestrator.RestoreAsync(LauncherModule.WithItsStores, cancellationToken)
            : orchestrator.RestoreAsync(cancellationToken)).ConfigureAwait(false);
        // The panel shows plain-words notices; the technical detail of the settings and of the
        // restore goes to the log and the report only.
        problems.AddRange(restore.Problems);

        // E5g: an app that died during the trial of the assistant left the screen changed.
        var trialRestore = await services.GetRequiredKeyedService<SessionOrchestrator>(AppServices.ScreenTrial)
            .RestoreAsync(cancellationToken).ConfigureAwait(false);
        problems.AddRange(trialRestore.Problems);
        progress?.PutBack(SessionRestoreResult.Together(restore, trialRestore));

        // For the Devices screen and the offer of a profile (E26); a missing or broken devices.json just starts a new list.
        await services.GetRequiredService<DeviceRegistry>().LoadAsync(cancellationToken).ConfigureAwait(false);

        var host = new AppHost(services, problems)
        {
            SettingsNotices = settingsNotices,
            RestoreNotices = [.. restore.Notices, .. trialRestore.Notices],
        };

        if (offline)
        {
            // E37a: no audio recovery or watcher, no pipe, no log reader, no watchdog, no controller.
            return host;
        }

        // Q4b: a mute this app left behind (crash) is undone at start and when Playnite plays again.
        await host.Piece<PlayniteAudioModule>().RecoverAsync().ConfigureAwait(false);
        if (restoreOnly)
        {
            return host;
        }

        await host.StartAudioWatcherAsync().ConfigureAwait(false);
        if (uiTestGamepad is not null)
        {
            // --ui-test (TA5): a scripted controller, and nothing that would end the stand-in stream
            // (no Sunshine is running, so the watchdog would put the PC back at once). The controller
            // watcher does run, so the overlay is opened by its combo like in a real stream (UX3).
            host.GamepadReader = uiTestGamepad;
            host.StartControllerWatcher();
            return host;
        }

        host.Piece<NamedPipeChannelServer>().Start();
        host.StartPlayniteRescue();
        host.StartLogMonitor();
        host.StartWatchdog();
        host.StartPlayniteClosedWatch();
        host.StartSilentLaunchers();
        host.StartControllerWatcher();
        return host;
    }

    /// <summary>A broken or unreadable settings.json must not stop the app: it runs with no
    /// profiles (so nothing is applied) and says why.</summary>
    private static async Task<AppSettings> ReadSettingsAsync(
        SettingsService service, string path, List<string> problems, List<UserNotice> notices, CancellationToken cancellationToken)
    {
        try
        {
            var loaded = await service.LoadAsync(path, cancellationToken).ConfigureAwait(false);
            if (loaded.Validation.IsValid)
            {
                return loaded.Settings;
            }

            problems.AddRange(loaded.Validation.Errors);
            notices.Add(new UserNotice(UserNotice.SettingsInvalid));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            problems.Add($"Não foi possível ler settings.json: {ex.Message}");
            notices.Add(new UserNotice(UserNotice.SettingsUnreadable));
        }

        return AppSettings.CreateDefault();
    }

    private static AppPaths UserPaths => new(SettingsPath, FileSessionSnapshotStore.DefaultPath(), PausedGamePath, DevicesPath);

    internal static ProcessReading ReadOwnProcess()
    {
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        return new ProcessReading(process.TotalProcessorTime, process.WorkingSet64);
    }
}
