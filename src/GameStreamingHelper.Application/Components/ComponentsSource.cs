using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Domain.Components;
using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Application.Components;

/// <summary>Each component against the approved list, for the Environment section of the diagnostic package (ADR 0038).</summary>
public sealed class ComponentsSource(IInstalledComponents installed) : IDiagnosticSource
{
    public string Name => "components";

    public Task<DiagnosticSourceResult> CollectAsync(DiagnosticWindow window, CancellationToken cancellationToken) =>
        Task.FromResult(new DiagnosticSourceResult(Name)
        {
            HasLog = false,
            Environment = [.. ApprovedComponents.All.Select(Describe)],
        });

    private string Describe(ApprovedComponent approved)
    {
        var found = installed.Find(approved.Id);
        string here = found is null ? "none" : found.Version ?? "unknown";
        return $"component {approved.Id}: {ComponentRule.StandingOf(found, approved.Version)} · installed {here} · approved {approved.Version}";
    }
}
