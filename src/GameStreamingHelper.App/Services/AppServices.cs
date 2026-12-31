using GameStreamingHelper.Application.Audio;
using GameStreamingHelper.Application.Channel;
using GameStreamingHelper.Application.CloseGame;
using GameStreamingHelper.Application.Devices;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Features;
using GameStreamingHelper.Application.Launcher;
using GameStreamingHelper.Application.Monitoring;
using GameStreamingHelper.Application.Overlay;
using GameStreamingHelper.Application.Pause;
using GameStreamingHelper.Application.Playnite;
using GameStreamingHelper.Application.Programs;
using GameStreamingHelper.Application.Session;
using GameStreamingHelper.Application.Settings;
using GameStreamingHelper.Application.Transitions;
using GameStreamingHelper.Domain.Features;
using GameStreamingHelper.Infrastructure.Audio;
using GameStreamingHelper.Infrastructure.Channel;
using GameStreamingHelper.Infrastructure.CloseGame;
using GameStreamingHelper.Infrastructure.Diagnostics;
using GameStreamingHelper.Infrastructure.Display;
using GameStreamingHelper.Infrastructure.Fps;
using GameStreamingHelper.Infrastructure.Launcher;
using GameStreamingHelper.Infrastructure.Monitoring;
using GameStreamingHelper.Infrastructure.Pause;
using GameStreamingHelper.Infrastructure.Playnite;
using GameStreamingHelper.Infrastructure.Programs;
using GameStreamingHelper.Infrastructure.Session;
using GameStreamingHelper.Infrastructure.Settings;
using GameStreamingHelper.Infrastructure.Startup;
using GameStreamingHelper.Infrastructure.Transitions;
using Microsoft.Extensions.DependencyInjection;

namespace GameStreamingHelper.App.Services;

/// <summary>
/// The list of the pieces of the app (M15, docs/adr/0006-hospedagem-do-app.md, addendum 1): one of each, for as long as the host
/// lives, each one made the first time somebody asks for it. A piece says in its constructor what it needs; only the ones that need
/// a path or a question to another piece are made by hand here. Nothing starts here: the order of the start is in <c>AppHost.cs</c>.
/// </summary>
internal static class AppServices
{
    /// <summary>The key of the second orchestrator, which only changes the main screen, with a file of its own (E5g).</summary>
    public const string ScreenTrial = "screen-trial";

    /// <param name="backdrop">The black window of the session; without it the session has no backdrop.</param>
    /// <param name="offline">The host of the UI tests: nothing in it can change the PC.</param>
    public static ServiceProvider Build(
        AppPaths paths,
        CurrentSettingsHolder settings,
        SettingsService settingsService,
        IDiagnosticLog log,
        ISessionBackdrop? backdrop,
        bool offline)
    {
        var services = new ServiceCollection();
        Describe(services, paths, settings, settingsService, log, backdrop, offline);
        return services.BuildServiceProvider();
    }

    /// <summary>The list itself, before anything is made.</summary>
    internal static void Describe(
        IServiceCollection services,
        AppPaths paths,
        CurrentSettingsHolder settings,
        SettingsService settingsService,
        IDiagnosticLog log,
        ISessionBackdrop? backdrop,
        bool offline)
    {
        // Made before the container, which does not dispose of them.
        services.AddSingleton(paths);
        services.AddSingleton(settings);
        services.AddSingleton<ICurrentSettingsProvider>(settings);
        services.AddSingleton(settingsService);
        services.AddSingleton(log);
        services.AddSingleton(TimeProvider.System);

        AddWindows(services);
        AddSession(services);
        AddGame(services);
        if (!offline)
        {
            AddWhatChangesThePc(services, backdrop);
        }
    }

    /// <summary>What talks to Windows, to Playnite and to the files.</summary>
    private static void AddWindows(IServiceCollection services)
    {
        services.AddSingleton<IFeatureFlags, FeatureFlags>();
        services.AddSingleton<ISettingsFileStore, FileSettingsFileStore>();
        services.AddSingleton<ISessionSnapshotStore>(all => new FileSessionSnapshotStore(all.GetRequiredService<AppPaths>().Snapshot));
        services.AddSingleton<IBootIdentityProvider, UptimeBootIdentityProvider>();
        services.AddSingleton<IGameWindowController, WindowsGameWindowController>();
        services.AddSingleton<IProcessController, WindowsProcessController>();
        services.AddSingleton<IElevatedGameCloser, WindowsElevatedGameCloser>();
        services.AddSingleton<IGameProcessSearch, WindowsGameProcessSearch>();
        services.AddSingleton<IWindowCoverage, WindowsWindowCoverage>();
        services.AddSingleton<IGameProcessLookup, WindowsGameProcessLookup>();
        services.AddSingleton<IProcessPauser, WindowsProcessPauser>();
        services.AddSingleton<ILauncherPrograms, WindowsLauncherPrograms>();
        services.AddSingleton<ITriggerFiles, TriggerFiles>();
        services.AddSingleton<ISystemFactsReader, WindowsSystemFactsReader>();
        services.AddSingleton<IGameDoNotDisturbSource, WindowsGameDoNotDisturbSource>();
        services.AddSingleton<IRtssOsd, RtssOsd>();
        services.AddSingleton<ISystemCursor, WindowsSystemCursor>();
        services.AddSingleton<ITaskbar, WindowsTaskbar>();

        // One reader of Playnite's game file for the whole app (ADR 0069): everyone gets the same answers.
        services.AddSingleton<IPlayniteGameReader, FilePlayniteGameReader>();
        services.AddSingleton<IPlayniteMuteNote, FilePlayniteMuteNote>();
        services.AddSingleton<IPlayniteWindowFinder, WindowsPlayniteWindowFinder>();
        services.AddSingleton<IPlayniteActivation, WindowsPlayniteActivation>();
        services.AddSingleton<IEndSessionPlaynite, WindowsEndSessionPlaynite>();
    }

    /// <summary>The start and the end of a stream, and what is known while it goes on.</summary>
    private static void AddSession(IServiceCollection services)
    {
        services.AddSingleton<SessionOrchestrator>();
        services.AddKeyedSingleton(ScreenTrial, (all, _) => new SessionOrchestrator(
            all.GetServices<PrimaryDisplayModule>(),
            new FileSessionSnapshotStore(all.GetRequiredService<AppPaths>().ScreenTrial),
            all.GetRequiredService<IBootIdentityProvider>()));
        services.AddSingleton<SessionStatusReader>();

        // One owner for what is known of the stream (ADR 0069): the curtain and whoever closes a game share it.
        services.AddSingleton<LiveSessionOwner>();
        services.AddSingleton<IGatedAppCheck, GatedAppCheck>();
        services.AddSingleton<TriggerChannelHandler>();
        services.AddSingleton<NamedPipeChannelServer>();

        services.AddSingleton(all => new DeviceRegistry(
            all.GetRequiredService<ISettingsFileStore>(),
            all.GetRequiredService<AppPaths>().Devices,
            all.GetRequiredService<TimeProvider>(),
            all.GetRequiredService<IDiagnosticLog>()));
        services.AddSingleton(all => new NewDeviceOffer(
            all.GetRequiredService<DeviceRegistry>(),
            all.GetRequiredService<CurrentSettingsHolder>(),
            () => all.GetRequiredService<IFeatureFlags>().IsEnabled(FeatureCatalog.OfferProfileKey),
            all.GetRequiredService<IDiagnosticLog>()));

        // PF2: the cost of the session (CPU and memory of this process), sampled only while a stream is on.
        services.AddSingleton(all => new CostSampler(
            AppHost.ReadOwnProcess,
            all.GetRequiredService<IDiagnosticLog>(),
            all.GetRequiredService<TimeProvider>(),
            Environment.ProcessorCount));
        services.AddSingleton<GameDoNotDisturbReport>();

        // E7f: what the stream left in memory, given back once the app is still again.
        services.AddSingleton(all => new SpareMemory(
            AppHost.ReadOwnProcess,
            GiveMemoryBack,
            () => IsStreamOn(all),
            all.GetRequiredService<TimeProvider>(),
            all.GetRequiredService<IDiagnosticLog>()));

        services.AddSingleton<IFixedPrograms>(all => new FixedProgramFiles(AppContext.BaseDirectory, all.GetRequiredService<AppPaths>().FixedPrograms));
        services.AddSingleton(all => new FixedProgramsService(
            all.GetRequiredService<IFixedPrograms>(),
            all.GetRequiredService<IFeatureFlags>(),
            () => IsStreamOn(all),
            all.GetRequiredService<TimeProvider>(),
            all.GetRequiredService<IDiagnosticLog>(),
            InstalledCopy.IsThisOne));
        services.AddSingleton(all => new MissingTriggerWatch(
            all.GetRequiredService<ITriggerFiles>(),
            all.GetRequiredService<ICurrentSettingsProvider>(),
            AppContext.BaseDirectory,
            all.GetRequiredService<TimeProvider>(),
            all.GetRequiredService<IDiagnosticLog>(),
            () => all.GetRequiredService<FixedProgramsService>().CommandsFolder));
        services.AddSingleton<VirtualGamepadCheck>();

        // What the session hides of Windows, which the desktop mode shows for a while (CE5, ADR 0070).
        services.AddSingleton<SessionCursor>();
        services.AddSingleton<HideTaskbarModule>();
        services.AddSingleton<HideCursorModule>();
    }

    private static bool IsStreamOn(IServiceProvider all) =>
        all.GetRequiredService<ISessionSnapshotStore>().Exists() || all.GetRequiredService<IEndSessionPlaynite>().GateRunning();

    /// <summary>The first pass finds the pictures nobody uses, which only let go of their memory afterwards; the second gives it all
    /// back to Windows.</summary>
    private static void GiveMemoryBack()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
    }

    /// <summary>The game in progress: which one it is, pausing it and closing it.</summary>
    private static void AddGame(IServiceCollection services)
    {
        services.AddSingleton<GameNameResolver>();
        services.AddSingleton<PauseTargetResolver>();
        services.AddSingleton(all => new GamePauseService(
            all.GetRequiredService<IGameWindowController>(),
            all.GetRequiredService<IProcessPauser>(),
            new FileSessionSnapshotStore(all.GetRequiredService<AppPaths>().Paused),
            all.GetRequiredService<ICurrentSettingsProvider>(),
            all.GetRequiredService<SessionStatusReader>(),
            all.GetRequiredService<TimeProvider>(),
            all.GetRequiredService<IDiagnosticLog>(),
            all.GetRequiredService<IElevatedGameCloser>(),
            all.GetRequiredService<PauseTargetResolver>()));

        // CE1: one wait for the game that was asked to close, whoever asked it.
        services.AddSingleton(all => new LeavingGameWait(
            all.GetRequiredService<IGameWindowController>(),
            all.GetRequiredService<IProcessController>(),
            all.GetRequiredService<IElevatedGameCloser>(),
            all.GetRequiredService<IGameProcessSearch>(),
            all.GetRequiredService<ICurrentSettingsProvider>(),
            all.GetRequiredService<LiveSessionOwner>(),
            () => all.GetRequiredService<GamePauseService>().FrozenProcess,
            all.GetRequiredService<TimeProvider>(),
            all.GetRequiredService<IDiagnosticLog>()));

        // M35: "Quit" in Moonlight asks the game Playnite opened to close.
        services.AddSingleton<QuitGameCloser>();
        services.AddSingleton<ICurtainCovers>(all => new CurtainCoverStore(
            all.GetRequiredService<AppPaths>().Covers,
            all.GetRequiredService<IDiagnosticLog>()));
        services.AddSingleton(all => new NowPlayingReader(
            all.GetRequiredService<IPlayniteGameReader>(),
            all.GetRequiredService<ICurtainCovers>(),
            all.GetRequiredService<GameNameResolver>().ConfirmedProcessId));
    }

    /// <summary>What an offline host does not have: whoever needs one of these goes without it.</summary>
    private static void AddWhatChangesThePc(IServiceCollection services, ISessionBackdrop? backdrop)
    {
        // One count of display changes for HDR and resolution (D-TELA-CONFERENCIA-ANTIGA).
        services.AddSingleton<DisplayChangeTurns>();
        services.AddSingleton<IPlayniteMixer, WindowsPlayniteMixer>();
        services.AddSingleton<IPlayniteDesktop, WindowsPlayniteDesktop>();
        services.AddSingleton<IPlayniteSessionRequest, FilePlayniteSessionRequest>();

        // The order of these lines is the order of a session's start; its end goes the other way (ADR 0002).
        AddModule<PrimaryDisplayModule>(services);
        AddModule<HdrModule>(services);
        AddModule<RtssFpsLimitModule>(services);
        AddModule<LauncherModule>(services);
        AddModule<PlayniteAudioModule>(services);
        AddModule<PlayniteDesktopModule>(services);
        AddModule<PlayniteSessionModule>(services);

        // E24: opens the stores' programs for the session and closes, later, the ones it opened.
        AddModule(services, all => new SilentLaunchersModule(
            all.GetRequiredService<ILauncherPrograms>(),
            all.GetRequiredService<IProcessController>(),
            new FileSessionSnapshotStore(all.GetRequiredService<AppPaths>().LaunchersToClose),
            all.GetRequiredService<ICurrentSettingsProvider>(),
            all.GetRequiredService<IFeatureFlags>(),
            all.GetRequiredService<ISessionSnapshotStore>().Exists,
            all.GetRequiredService<IDiagnosticLog>(),
            all.GetRequiredService<TimeProvider>()));
        services.AddSingleton<IEnvironmentModule>(all => all.GetRequiredService<HideTaskbarModule>());
        if (backdrop is not null)
        {
            services.AddSingleton(backdrop);
            AddModule<SessionBackdropModule>(services);
        }

        // D-PLAYNITE-CONTROLE-SAIDA: a Playnite left in front without being activated ignores the controller.
        AddModule(services, all => new PlayniteInputModule(
            all.GetRequiredService<IPlayniteGameReader>(),
            all.GetRequiredService<IPlayniteWindowFinder>(),
            all.GetRequiredService<IGameWindowController>().GetForeground,
            all.GetRequiredService<IPlayniteActivation>(),
            all.GetRequiredService<ICurrentSettingsProvider>(),
            all.GetRequiredService<TimeProvider>(),
            all.GetRequiredService<IDiagnosticLog>()));
        AddModule<RtssOsdModule>(services);
        services.AddSingleton<IEnvironmentModule>(all => all.GetRequiredService<HideCursorModule>());

        services.AddSingleton(all => new PlayniteDesktopReturn(
            all.GetRequiredService<PlayniteDesktopModule>(),
            all.GetRequiredService<TimeProvider>(),
            Task.Delay,
            all.GetRequiredService<IDiagnosticLog>()));

        // "End session" of the overlay (I43a, ADR 0068), and what it closes besides the game.
        services.AddSingleton<IStreamGroup>(_ => new WindowsStreamGroup(StreamGroupFile.DefaultPath));
        services.AddSingleton(all => new StreamLeftovers(
            all.GetRequiredService<IStreamGroup>(),
            all.GetRequiredService<IEndSessionPlaynite>(),
            all.GetRequiredService<IGameWindowController>(),
            all.GetRequiredService<ICurrentSettingsProvider>(),
            all.GetRequiredService<LiveSessionOwner>(),
            all.GetRequiredService<GameNameResolver>().Display,
            all.GetRequiredService<TimeProvider>(),
            Task.Delay,
            all.GetRequiredService<IDiagnosticLog>()));
        services.AddSingleton(all => new EndSessionService(
            all.GetRequiredService<QuitGameCloser>(),
            all.GetRequiredService<IEndSessionPlaynite>(),
            all.GetRequiredService<IPlayniteGameReader>(),
            all.GetRequiredService<SessionStatusReader>(),
            all.GetRequiredService<TimeProvider>(),
            Task.Delay,
            all.GetRequiredService<IDiagnosticLog>(),
            all.GetRequiredService<StreamLeftovers>()));
    }

    /// <summary>A part of the session, found by its own name and among all of them.</summary>
    private static void AddModule<TModule>(IServiceCollection services, Func<IServiceProvider, TModule>? make = null)
        where TModule : class, IEnvironmentModule
    {
        if (make is null)
        {
            services.AddSingleton<TModule>();
        }
        else
        {
            services.AddSingleton(make);
        }

        services.AddSingleton<IEnvironmentModule>(all => all.GetRequiredService<TModule>());
    }
}
