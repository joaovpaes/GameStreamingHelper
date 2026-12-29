using GameStreamingHelper.Application.Diagnostics;

namespace GameStreamingHelper.Application.Health;

/// <summary>What the Health screen would say, in one line of the Environment section of the diagnostic package (ADR 0038): only what is not
/// right, by its own names.</summary>
public sealed class HealthSource(HealthReader reader) : IDiagnosticSource
{
    public string Name => "health";

    public async Task<DiagnosticSourceResult> CollectAsync(DiagnosticWindow window, CancellationToken cancellationToken)
    {
        var items = await reader.ReadAsync(cancellationToken).ConfigureAwait(false);
        return new DiagnosticSourceResult(Name) { HasLog = false, Environment = [Describe(items)] };
    }

    /// <summary>One line, without versions or names of the PC.</summary>
    public static string Describe(IReadOnlyList<HealthItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        string[] rest = [.. items.Where(item => item.Level != HealthLevel.Ok).OrderByDescending(item => item.Level).Select(item => $"{item.Finding} ({item.Level})")];
        return $"health: {items.Count(item => item.Level == HealthLevel.Ok)} of {items.Count} ok" + (rest.Length == 0 ? string.Empty : " · " + string.Join(" · ", rest));
    }
}
