using System.IO;
using System.Security;
using GameStreamingHelper.Application.Health;
using GameStreamingHelper.Application.Setup;
using GameStreamingHelper.Infrastructure.Startup;

namespace GameStreamingHelper.App.Services;

/// <summary>The assistant that sets the PC up (docs/adr/0027-instalacao-completa-e-smart-wizard.md, decision of E5).</summary>
internal sealed partial class AppHost
{
    /// <summary>One for as long as the app is open: closing its window does not stop what it is doing. Null until <see cref="PrepareHealth"/>.</summary>
    internal SetupAssistant? Assistant { get; private set; }

    /// <summary>After the programs, Sunshine and the Health screen, whose pieces do the work.</summary>
    /// <param name="fix">What the buttons of the Health screen do.</param>
    /// <param name="startup">Opens the app with Windows.</param>
    /// <param name="streamOn">Whether there is a stream, or something of one.</param>
    internal void UseAssistant(Func<HealthItem, CancellationToken, Task<HealthAnswer>> fix, WindowsStartupRegistration startup, Func<bool> streamOn)
    {
        if (Components is not { } components || Sunshine is not { } sunshine || Health is not { } health || _together is not { } together)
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
        Assistant = new SetupAssistant(health, components, sunshine, () => StartsWithWindows(startup), runner, TimeProvider.System);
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
