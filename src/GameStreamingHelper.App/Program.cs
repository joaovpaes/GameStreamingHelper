using System.Diagnostics.CodeAnalysis;
using GameStreamingHelper.App.Services;
using GameStreamingHelper.Application.Programs;
using GameStreamingHelper.Infrastructure.Diagnostics;
using GameStreamingHelper.Infrastructure.Startup;
using Velopack;

namespace GameStreamingHelper.App;

/// <summary>The start of the app. The installed copy answers the installer first, before any window
/// (docs/adr/0028-instalador-e-atualizacao-com-velopack.md); for the copy of the zip nothing changes.</summary>
internal static class Program
{
    [STAThread]
    public static void Main()
    {
        // Not for the zip: Velopack would write a log of its own at every start, with folders of the person (P11). The packer looks for
        // this call here, in Main.
        if (InstalledCopy.IsThisOne)
        {
            // The programs the app opens inherit its working folder, and one sitting in the folder of the app keeps it from being
            // updated (docs/plano/s5-resultado.md).
            Environment.CurrentDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            // Without the auto apply, which would install an update without the person's click (ADR 0028, section 3).
            VelopackApp.Build()
                .SetAutoApplyOnStartup(false)
                .OnBeforeUninstallFastCallback(_ => SayFarewell())
                .Run();
        }

        var app = new App();
        app.InitializeComponent();
        app.Run();
    }

    [SuppressMessage("Usage", "VSTHRD002:Avoid problematic synchronous waits", Justification = "Velopack calls it and ends the process when it returns; no window and no message loop exist yet.")]
    private static void SayFarewell()
    {
        using var log = new FileDiagnosticLog(FileDiagnosticLog.DefaultPath);
        using var onlyCopy = InstanceLock.TryTake(App.InstanceNames, out _);
        var farewell = new UninstallFarewell(
            onlyCopy is null ? null : stopping => AppHost.PutPcBackAsync(log, stopping),
            () => new WindowsStartupRegistration().DisableFor(Environment.ProcessPath!),
            log);
        Task.Run(farewell.RunAsync).GetAwaiter().GetResult();
    }
}
