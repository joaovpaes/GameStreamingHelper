using System.IO;
using System.Security;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Health;
using GameStreamingHelper.Application.Session;
using GameStreamingHelper.Application.Setup;
using GameStreamingHelper.Domain.Settings;
using GameStreamingHelper.Infrastructure.Startup;

namespace GameStreamingHelper.App.Services;

/// <summary>The assistant that sets the PC up (docs/adr/0027-instalacao-completa-e-smart-wizard.md, decision of E5).</summary>
internal sealed partial class AppHost
{
    /// <summary>One for as long as the app is open: closing its window does not stop what it is doing. Null until <see cref="PrepareHealth"/>.</summary>
    internal SetupAssistant? Assistant { get; private set; }

    /// <summary>Changes the main screen, and nothing else, with a file of its own for the way back (E5g).</summary>
    private SessionOrchestrator? TrialScreen { get; init; }

    private ScreenTrial? _screenTrial;
    private bool _assistantOpened;

    /// <summary>It says that the assistant was already opened once on this PC.</summary>
    private string AssistantOpenedFile => Path.Combine(Path.GetDirectoryName(SettingsFile)!, "state", "assistant-opened");

    /// <summary>The first time the main window shows with the switch on, the assistant opens by itself; never over a stream (P1).</summary>
    internal bool OpensAssistantAlone => Assistant is not null && HealthOn && !_assistantOpened && !IsStreamOn(_store) && !File.Exists(AssistantOpenedFile);

    internal void AssistantOpened()
    {
        _assistantOpened = true;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(AssistantOpenedFile)!);
            File.WriteAllBytes(AssistantOpenedFile, []);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // It opens by itself again the next time the app starts, and that is all.
            _diagnosticLog.Write(DiagnosticLevel.Warning, "setup", DiagnosticEvents.Setup, "could not write down that the assistant was opened: " + ex.GetType().Name);
        }
    }

    /// <summary>After the programs, Sunshine and the Health screen, whose pieces do the work.</summary>
    /// <param name="fix">What the buttons of the Health screen do.</param>
    /// <param name="startup">Opens the app with Windows.</param>
    /// <param name="screenNow">The size of the main screen; null when it cannot be read.</param>
    /// <param name="screenSizes">The sizes it accepts.</param>
    /// <param name="streamOn">Whether there is a stream, or something of one.</param>
    internal void UseAssistant(
        Func<HealthItem, CancellationToken, Task<HealthAnswer>> fix,
        WindowsStartupRegistration startup,
        Func<Resolution?> screenNow,
        Func<IReadOnlyList<Resolution>> screenSizes,
        Func<bool> streamOn)
    {
        if (Components is not { } components || Sunshine is not { } sunshine || Health is not { } health || _together is not { } together
            || TrialScreen is not { } screen)
        {
            return;
        }

        var runner = new SetupRunner(
            components,
            together,
            sunshine,
            (what, token) => fix(ItemOf(what), token),
            () => startup.Enable(Environment.ProcessPath ?? throw new InvalidOperationException("the path of the app is unknown")),
            streamOn,
            TimeProvider.System,
            _diagnosticLog);
        _screenTrial = new ScreenTrial(screen, _handler.RunInTurnAsync, screenNow, screenSizes, streamOn, TimeProvider.System, _diagnosticLog);
        _handler.SessionStarting = _screenTrial.GiveWayAsync;
        Assistant = new SetupAssistant(health, components, sunshine, () => StartsWithWindows(startup), runner, _screenTrial, TimeProvider.System);
    }

    /// <summary>The line of the Health screen with this button.</summary>
    private static HealthItem ItemOf(HealthFix fix) => fix == HealthFix.InstallExtension
        ? new HealthItem(HealthSubject.Extension, HealthLevel.Attention, HealthFinding.ExtensionMissing, fix)
        : new HealthItem(HealthSubject.SunshineLog, HealthLevel.Attention, HealthFinding.LogNotSet, fix);

    private static bool? StartsWithWindows(WindowsStartupRegistration startup)
    {
        try
        {
            return startup.IsEnabled();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException or IOException)
        {
            return null;
        }
    }
}
