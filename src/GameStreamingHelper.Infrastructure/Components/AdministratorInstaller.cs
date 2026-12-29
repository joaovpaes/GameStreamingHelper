using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;
using GameStreamingHelper.Application.Components;
using GameStreamingHelper.Infrastructure.Programs;
using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Infrastructure.Components;

/// <summary>
/// The app's side of installing Sunshine, ViGEmBus and RTSS (docs/adr/0017-fechar-jogo-de-administrador.md, section 11): starts the auxiliary
/// next to the app through UAC, once for all of them, with their names and nothing else. The auxiliary takes the files from the folder of
/// <see cref="ComponentDownloads"/> and checks them by itself.
/// </summary>
/// <param name="auxiliary">The auxiliary; only the tests give another one.</param>
public sealed class AdministratorInstaller(string? auxiliary = null) : IComponentInstaller
{
    private readonly string _auxiliary = auxiliary ?? Path.Combine(AppContext.BaseDirectory, ElevatedCloseContract.ExecutableName);

    /// <summary>Seen before the download and the prompt. The auxiliary looks closer: RTSS can be closed and still have files in use.</summary>
    public bool IsOpen(ComponentId id)
    {
        if (id != ComponentId.Rtss)
        {
            return false;
        }

        Process[] found = Process.GetProcessesByName("RTSS");
        foreach (Process process in found)
        {
            process.Dispose();
        }

        return found.Length > 0;
    }

    public async Task<IReadOnlyList<ComponentInstallResult>> InstallAsync(
        IReadOnlyList<ApprovedComponent> components, CancellationToken cancellationToken)
    {
        using var identity = WindowsIdentity.GetCurrent();
        string arguments = AdministratorRequest.ArgumentsFor(identity.User?.Value ?? string.Empty, components);
        int? code;
        try
        {
            code = await AdministratorRun.RunAsync(_auxiliary, arguments, cancellationToken).ConfigureAwait(false);
        }
        catch (Win32Exception ex)
        {
            // The auxiliary is gone, taken by an antivirus for instance (ADR 0061).
            return [.. components.Select(_ => new ComponentInstallResult(ComponentInstallOutcome.Failed, ex.NativeErrorCode))];
        }

        return [.. components.Select(component => new ComponentInstallResult(AdministratorRequest.OutcomeOf(component.Id, code), code))];
    }
}
