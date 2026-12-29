using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;
using GameStreamingHelper.Application.Components;
using GameStreamingHelper.Application.Setup;
using GameStreamingHelper.Application.Sunshine;
using GameStreamingHelper.Infrastructure.Programs;
using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Infrastructure.Components;

/// <summary>
/// The app's side of installing Sunshine, ViGEmBus and RTSS (docs/adr/0017-fechar-jogo-de-administrador.md, section 11): starts the auxiliary
/// next to the app through UAC, once for all of them, with their names and nothing else. The auxiliary takes the files from the folder of
/// <see cref="ComponentDownloads"/> and checks them by itself. For the assistant, the same prompt also changes Sunshine (section 13).
/// </summary>
/// <param name="auxiliary">The auxiliary; only the tests give another one.</param>
public sealed class AdministratorInstaller(string? auxiliary = null) : IComponentInstaller, IPcSetup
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
        (int? code, int? problem) = await AskAsync(sid => AdministratorRequest.ArgumentsFor(sid, components), cancellationToken).ConfigureAwait(false);
        return problem is not null
            ? AllFailed(components, problem)
            : [.. components.Select(component => new ComponentInstallResult(AdministratorRequest.OutcomeOf(component.Id, code), code))];
    }

    public async Task<PcSetupResult> RunAsync(
        IReadOnlyList<ApprovedComponent> components, SunshineFiles? seen, SunshineParts parts, CancellationToken cancellationToken)
    {
        (int? code, int? problem) = await AskAsync(sid => PcSetupRequest.ArgumentsFor(sid, components, seen, parts), cancellationToken).ConfigureAwait(false);
        return problem is not null
            ? new PcSetupResult(AllFailed(components, problem), new SunshineSetupResult(SunshineSetupOutcome.Failed, problem))
            : PcSetupRequest.ResultOf(components, code);
    }

    private static List<ComponentInstallResult> AllFailed(IReadOnlyList<ApprovedComponent> components, int? problem) =>
        [.. components.Select(_ => new ComponentInstallResult(ComponentInstallOutcome.Failed, problem))];

    /// <returns>What the auxiliary answered, null when the prompt was refused; or why Windows did not even open it.</returns>
    private async Task<(int? Code, int? Problem)> AskAsync(Func<string, string> argumentsFor, CancellationToken cancellationToken)
    {
        using var identity = WindowsIdentity.GetCurrent();
        try
        {
            return (await AdministratorRun.RunAsync(_auxiliary, argumentsFor(identity.User?.Value ?? string.Empty), cancellationToken).ConfigureAwait(false), null);
        }
        catch (Win32Exception ex)
        {
            // The auxiliary is gone, taken by an antivirus for instance (ADR 0061).
            return (null, ex.NativeErrorCode);
        }
    }
}
