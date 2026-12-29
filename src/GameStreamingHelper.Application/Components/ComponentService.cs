using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Updates;
using GameStreamingHelper.Domain.Components;
using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Application.Components;

/// <summary>
/// Downloads and installs the programs of the approved list, only when asked and never with a stream on
/// (docs/adr/0027-instalacao-completa-e-smart-wizard.md, decision of E21). One thing at a time: what is asked meanwhile is ignored.
/// </summary>
/// <param name="installed">What is on the PC.</param>
/// <param name="downloads">Brings the files.</param>
/// <param name="forThePerson">Installs what needs no administrator.</param>
/// <param name="forThePc">Installs the rest, all of it in one administrator prompt (P4).</param>
/// <param name="streamOn">Whether there is a stream, or something of one: a session to undo, the gate running.</param>
/// <param name="timeProvider">The clock.</param>
/// <param name="log">The log.</param>
public sealed class ComponentService(
    IInstalledComponents installed,
    IComponentDownloads downloads,
    IComponentInstaller forThePerson,
    IComponentInstaller forThePc,
    Func<bool> streamOn,
    TimeProvider timeProvider,
    IDiagnosticLog log)
{
    private const string Area = "app";

    private volatile IReadOnlyList<ComponentState> _all = [];
    private int _busy;

    /// <summary>Raised on any thread, after <see cref="All"/> or <see cref="IsBusy"/> changed.</summary>
    public event Action? Changed;

    /// <summary>In the order of the approved list; empty before the first look.</summary>
    public IReadOnlyList<ComponentState> All => _all;

    /// <summary>Something is being downloaded or installed.</summary>
    public bool IsBusy => Volatile.Read(ref _busy) != 0;

    /// <summary>Reads the PC again. It reads whole files, so not on the thread of the screen.</summary>
    public void Look() => Alone(() => Publish([.. ApprovedComponents.All.Select(LookAgainAt)]));

    /// <summary>The person went to the page of a program that had just arrived: there is nothing more to say about it.</summary>
    public void Opened(ComponentId id) => Alone(() => Change(id, state => state with { JustArrived = false }));

    /// <summary>Only brings the file: installing it is another click.</summary>
    public Task DownloadAsync(ComponentId id, CancellationToken cancellationToken) =>
        RunAsync([id], async wanted => await BringAsync(wanted[0], cancellationToken).ConfigureAwait(false), cancellationToken);

    /// <summary>Installs these, bringing first the files that are not here yet. One that goes wrong does not stop the others.</summary>
    public Task InstallAsync(IReadOnlyCollection<ComponentId> ids, CancellationToken cancellationToken) =>
        RunAsync(ids, wanted => InstallAsync(wanted, cancellationToken), cancellationToken);

    private async Task InstallAsync(IReadOnlyList<ApprovedComponent> wanted, CancellationToken cancellationToken)
    {
        List<ApprovedComponent> ready = [];
        // An open program is seen before the download, so nobody waits for a file that cannot be used yet.
        foreach (var component in WithoutOpen(wanted))
        {
            if (StateOf(component.Id).Step == ComponentStep.Downloaded || await BringAsync(component, cancellationToken).ConfigureAwait(false))
            {
                ready.Add(component);
            }
        }

        foreach (var together in ready.GroupBy(component => component.ForAllUsers).OrderBy(group => group.Key))
        {
            await RunInstallerAsync(together, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task RunInstallerAsync(IEnumerable<ApprovedComponent> together, CancellationToken cancellationToken)
    {
        // Again: the download took a while.
        var components = WithoutOpen(together);
        if (components.Count == 0)
        {
            return;
        }

        if (streamOn())
        {
            Refuse(components);
            return;
        }

        foreach (var component in components)
        {
            Change(component.Id, state => state with { Step = ComponentStep.Installing });
        }

        var results = await RunInstallerAsync(components, cancellationToken).ConfigureAwait(false);
        foreach ((var component, var result) in components.Zip(results))
        {
            // What is on the PC now says how it went, not the installer: some end well without having done it (S5).
            var now = LookAt(component);
            if (now.Standing == ComponentStanding.Ready)
            {
                Change(component.Id, before => now with
                {
                    RestartNeeded = result.Outcome == ComponentInstallOutcome.RestartNeeded,
                    JustArrived = before.Standing == ComponentStanding.Missing,
                });
                log.Write(DiagnosticLevel.Info, Area, DiagnosticEvents.Component, $"{component.Id} {now.Version} installed ({result.Outcome})");
                continue;
            }

            var problem = ProblemOf(result.Outcome);
            Change(component.Id, _ => now with { Problem = problem });
            log.Write(DiagnosticLevel.Warning, Area, DiagnosticEvents.ComponentFailed, $"{component.Id} {component.Version}: {problem} (code {result.Code})");
        }
    }

    private static ComponentProblem ProblemOf(ComponentInstallOutcome outcome) => outcome switch
    {
        ComponentInstallOutcome.NotAllowed => ComponentProblem.NotAllowed,
        ComponentInstallOutcome.OtherAccount => ComponentProblem.OtherAccount,
        ComponentInstallOutcome.StreamOn => ComponentProblem.StreamOn,
        ComponentInstallOutcome.InUse => ComponentProblem.ProgramOpen,
        ComponentInstallOutcome.WrongFile => ComponentProblem.WrongFile,
        ComponentInstallOutcome.Busy => ComponentProblem.WindowsBusy,
        _ => ComponentProblem.NotInstalled,
    };

    private async Task<IReadOnlyList<ComponentInstallResult>> RunInstallerAsync(List<ApprovedComponent> components, CancellationToken cancellationToken)
    {
        try
        {
            return await InstallerOf(components[0]).InstallAsync(components, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // Any kind: what is on the PC still has to be read again, and the person has to be able to try again.
            log.Write(DiagnosticLevel.Warning, Area, DiagnosticEvents.ComponentFailed, "the installer did not run: " + ex.GetType().Name);
            return [.. components.Select(_ => new ComponentInstallResult(ComponentInstallOutcome.Failed))];
        }
    }

    private List<ApprovedComponent> WithoutOpen(IEnumerable<ApprovedComponent> components)
    {
        List<ApprovedComponent> closed = [];
        foreach (var component in components)
        {
            if (InstallerOf(component).IsOpen(component.Id))
            {
                Change(component.Id, state => state with { Problem = ComponentProblem.ProgramOpen });
            }
            else
            {
                closed.Add(component);
            }
        }

        return closed;
    }

    /// <summary>True when the approved file is on the PC.</summary>
    private async Task<bool> BringAsync(ApprovedComponent component, CancellationToken cancellationToken)
    {
        if (streamOn())
        {
            Refuse([component]);
            return false;
        }

        Change(component.Id, state => state with { Step = ComponentStep.Downloading, Percent = 0 });
        var problem = ComponentProblem.None;
        string reason = string.Empty;
        try
        {
            var end = ComponentDownloadEnd.Here;
            bool ended = await StreamStop.RunAsync(
                async token => end = await downloads.DownloadAsync(
                    component, percent => Change(component.Id, state => state with { Percent = percent }), token).ConfigureAwait(false),
                streamOn,
                timeProvider,
                cancellationToken).ConfigureAwait(false);
            problem = !ended ? ComponentProblem.StreamOn : end switch
            {
                ComponentDownloadEnd.Here => ComponentProblem.None,
                ComponentDownloadEnd.SiteOut => ComponentProblem.SiteOut,
                _ => ComponentProblem.WrongFile,
            };
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // Any kind: the person has to be able to try again. Only the kind goes to the log: a message can carry a folder of the person (P11).
            problem = ComponentProblem.DownloadFailed;
            reason = ": " + ex.GetType().Name;
        }

        Change(component.Id, state => state with { Step = problem == ComponentProblem.None ? ComponentStep.Downloaded : ComponentStep.Idle, Problem = problem });
        if (problem is ComponentProblem.None or ComponentProblem.StreamOn)
        {
            log.Write(DiagnosticLevel.Info, Area, DiagnosticEvents.Component, $"{component.Id} {component.Version}: {(problem == ComponentProblem.None ? "downloaded" : "download stopped, a stream began")}");
        }
        else
        {
            log.Write(DiagnosticLevel.Warning, Area, DiagnosticEvents.ComponentFailed, $"{component.Id} {component.Version}: {problem}{reason}");
        }

        return problem == ComponentProblem.None;
    }

    private async Task RunAsync(
        IReadOnlyCollection<ComponentId> ids, Func<IReadOnlyList<ApprovedComponent>, Task> work, CancellationToken cancellationToken)
    {
        if (Interlocked.Exchange(ref _busy, 1) != 0)
        {
            return;
        }

        try
        {
            List<ApprovedComponent> wanted = [.. _all.Where(state => state.CanInstall && ids.Contains(state.Id)).Select(state => ApprovedComponents.Of(state.Id))];
            foreach (var component in wanted)
            {
                Change(component.Id, state => state with { Problem = ComponentProblem.None });
            }

            if (wanted.Count > 0)
            {
                await work(wanted).ConfigureAwait(false);
            }
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            // The app is closing. An installer that already began goes on by itself.
        }
        finally
        {
            Free();
        }
    }

    private void Alone(Action work)
    {
        if (Interlocked.Exchange(ref _busy, 1) != 0)
        {
            return;
        }

        try
        {
            work();
        }
        finally
        {
            Free();
        }
    }

    private void Free()
    {
        Volatile.Write(ref _busy, 0);
        Changed?.Invoke();
    }

    /// <summary>What is left for the person to do does not go away by looking.</summary>
    private ComponentState LookAgainAt(ApprovedComponent component)
    {
        var now = LookAt(component);
        return _all.FirstOrDefault(state => state.Id == component.Id) is { } before && before.Version == now.Version
            ? now with { RestartNeeded = before.RestartNeeded, JustArrived = before.JustArrived }
            : now;
    }

    private ComponentState LookAt(ApprovedComponent component)
    {
        var found = installed.Find(component.Id);
        var state = new ComponentState(component.Id, ComponentRule.StandingOf(found, component.Version), found?.Version);
        if (state.CanInstall && downloads.IsHere(component))
        {
            return state with { Step = ComponentStep.Downloaded };
        }

        // Already installed, or a file of an older list: it has no more use, and one of them has 160 MB.
        downloads.Delete(component);
        return state;
    }

    private void Refuse(IReadOnlyList<ApprovedComponent> components)
    {
        log.Write(DiagnosticLevel.Info, Area, DiagnosticEvents.Component, "programs wait: there is a stream");
        foreach (var component in components)
        {
            Change(component.Id, state => state with { Problem = ComponentProblem.StreamOn });
        }
    }

    private IComponentInstaller InstallerOf(ApprovedComponent component) => component.ForAllUsers ? forThePc : forThePerson;

    private ComponentState StateOf(ComponentId id) => _all.Single(state => state.Id == id);

    private void Change(ComponentId id, Func<ComponentState, ComponentState> change) =>
        Publish([.. _all.Select(state => state.Id == id ? change(state) : state)]);

    private void Publish(IReadOnlyList<ComponentState> all)
    {
        _all = all;
        Changed?.Invoke();
    }
}
