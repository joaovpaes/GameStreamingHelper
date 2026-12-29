using GameStreamingHelper.Application.Components;
using GameStreamingHelper.Domain.Components;
using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Application.Tests.Components;

/// <summary>What is on the PC.</summary>
internal sealed class FakeInstalled : Dictionary<ComponentId, InstalledComponent>, IInstalledComponents
{
    public InstalledComponent? Find(ComponentId id) => TryGetValue(id, out var found) ? found : null;
}

internal sealed class FakeDownloads : IComponentDownloads
{
    public HashSet<ComponentId> Here { get; } = [];

    public List<ComponentId> Downloaded { get; } = [];

    public List<ComponentId> Deleted { get; } = [];

    /// <summary>What arrives is another file.</summary>
    public HashSet<ComponentId> Wrong { get; } = [];

    /// <summary>Their sites do not answer.</summary>
    public HashSet<ComponentId> SiteOut { get; } = [];

    public Action<Action<int>> OnDownload { get; set; } = _ => { };

    /// <summary>Keeps the download going until it is set.</summary>
    public TaskCompletionSource? Hold { get; set; }

    public bool IsHere(ApprovedComponent component) => Here.Contains(component.Id);

    public async Task<ComponentDownloadEnd> DownloadAsync(ApprovedComponent component, Action<int> progress, CancellationToken cancellationToken)
    {
        Downloaded.Add(component.Id);
        OnDownload(progress);
        if (Hold is not null)
        {
            await Hold.Task.WaitAsync(cancellationToken);
        }

        if (SiteOut.Contains(component.Id))
        {
            return ComponentDownloadEnd.SiteOut;
        }

        if (Wrong.Contains(component.Id))
        {
            return ComponentDownloadEnd.WrongFile;
        }

        Here.Add(component.Id);
        return ComponentDownloadEnd.Here;
    }

    public void Delete(ApprovedComponent component)
    {
        Deleted.Add(component.Id);
        Here.Remove(component.Id);
    }
}

/// <summary>An installer that leaves the approved version on the PC, unless told otherwise.</summary>
internal sealed class FakeInstaller(FakeInstalled installed) : IComponentInstaller
{
    public HashSet<ComponentId> Open { get; } = [];

    /// <summary>These end without having installed anything.</summary>
    public HashSet<ComponentId> DoNothing { get; } = [];

    public ComponentInstallResult Result { get; set; } = new(ComponentInstallOutcome.Done, 0);

    /// <summary>For the ones that go differently from <see cref="Result"/>.</summary>
    public Dictionary<ComponentId, ComponentInstallResult> Results { get; } = [];

    public Exception? Throws { get; set; }

    /// <summary>What each run was asked for.</summary>
    public List<ComponentId[]> Runs { get; } = [];

    public bool IsOpen(ComponentId id) => Open.Contains(id);

    public Task<IReadOnlyList<ComponentInstallResult>> InstallAsync(
        IReadOnlyList<ApprovedComponent> components, CancellationToken cancellationToken)
    {
        Runs.Add([.. components.Select(component => component.Id)]);
        if (Throws is not null)
        {
            return Task.FromException<IReadOnlyList<ComponentInstallResult>>(Throws);
        }

        foreach (var component in components.Where(component => !DoNothing.Contains(component.Id)))
        {
            installed[component.Id] = new InstalledComponent(component.Version);
        }

        return Task.FromResult<IReadOnlyList<ComponentInstallResult>>(
            [.. components.Select(component => Results.GetValueOrDefault(component.Id, Result))]);
    }
}
