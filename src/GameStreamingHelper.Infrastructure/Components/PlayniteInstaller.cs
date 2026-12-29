using System.ComponentModel;
using System.Diagnostics;
using GameStreamingHelper.Application.Components;
using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Infrastructure.Components;

/// <summary>
/// Installs Playnite for the person who uses the app, with its own installer and no administrator (P4). Playnite opens by itself at the end
/// (docs/plano/e21-resultado.md).
/// </summary>
/// <param name="playniteOpen">Its installer gives up at once, changing nothing, while Playnite is open.</param>
/// <param name="folder">Where the approved file is; only the tests give another one.</param>
/// <param name="limit">How long to wait for the installer; it is never stopped halfway.</param>
public sealed class PlayniteInstaller(Func<bool> playniteOpen, string? folder = null, TimeSpan? limit = null) : IComponentInstaller
{
    /// <summary>No window, no question, no restart of Windows.</summary>
    private const string Arguments = "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /NOCANCEL";

    private readonly TimeSpan _limit = limit ?? TimeSpan.FromMinutes(10);

    public bool IsOpen(ComponentId id) => id == ComponentId.Playnite && playniteOpen();

    public async Task<IReadOnlyList<ComponentInstallResult>> InstallAsync(
        IReadOnlyList<ApprovedComponent> components, CancellationToken cancellationToken) =>
        [await InstallAsync(components.Single(), cancellationToken).ConfigureAwait(false)];

    private async Task<ComponentInstallResult> InstallAsync(ApprovedComponent playnite, CancellationToken cancellationToken)
    {
        string setup = Path.Combine(folder ?? ComponentDownloads.DefaultFolder, playnite.Setup.Name);
        try
        {
            // Held until the installer ends, so what runs is what was checked.
            await using var held = new FileStream(setup, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (!playnite.Setup.Matches(held))
            {
                return new ComponentInstallResult(ComponentInstallOutcome.WrongFile);
            }

            using var process = Process.Start(new ProcessStartInfo(setup, Arguments)
            {
                UseShellExecute = false,
                WorkingDirectory = Environment.SystemDirectory,
            })!;
            await process.WaitForExitAsync(cancellationToken).WaitAsync(_limit, cancellationToken).ConfigureAwait(false);
            return new ComponentInstallResult(process.ExitCode == 0 ? ComponentInstallOutcome.Done : ComponentInstallOutcome.Failed, process.ExitCode);
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or UnauthorizedAccessException or TimeoutException)
        {
            return new ComponentInstallResult(ComponentInstallOutcome.Failed, (ex as Win32Exception)?.NativeErrorCode);
        }
    }
}
