using System.Buffers;

namespace GameStreamingHelper.Domain.Components;

/// <summary>A component found on the PC.</summary>
/// <param name="Version">As written by its installer; null when it could not be read.</param>
/// <param name="CanUpdate">False when it was installed in a way the approved installer does not take over.</param>
/// <param name="Publisher">Who made it, as its installer tells Windows; null when it does not.</param>
public sealed record InstalledComponent(string? Version, bool CanUpdate = true, string? Publisher = null);

/// <summary>Where a component of the PC stands against the approved version.</summary>
public enum ComponentStanding
{
    /// <summary>Not on the PC: the app can install it.</summary>
    Missing,

    /// <summary>Older than the approved one: the app can update it.</summary>
    Old,

    /// <summary>Older than the approved one, but the app must not touch it: the person updates it.</summary>
    ByHand,

    /// <summary>The approved version or a newer one. The app never goes back to an older version.</summary>
    Ready,

    /// <summary>On the PC, in a version nobody can tell: it is left alone.</summary>
    Unreadable,
}

/// <summary>Compares what is on the PC with the approved list
/// (docs/adr/0027-instalacao-completa-e-smart-wizard.md). Only reads (P8).</summary>
public static class ComponentRule
{
    private static readonly SearchValues<char> _versionCharacters = SearchValues.Create("0123456789.");

    public static ComponentStanding StandingOf(InstalledComponent? installed, string approvedVersion)
    {
        if (installed is null)
        {
            return ComponentStanding.Missing;
        }

        if (Parse(installed.Version) is not { } here || Parse(approvedVersion) is not { } approved)
        {
            return ComponentStanding.Unreadable;
        }

        if (Compare(here, approved) >= 0)
        {
            return ComponentStanding.Ready;
        }

        return installed.CanUpdate ? ComponentStanding.Old : ComponentStanding.ByHand;
    }

    /// <summary>Whether it is ahead of the approved version; false when either cannot be told.</summary>
    public static bool IsNewer(string? installedVersion, string approvedVersion) =>
        Parse(installedVersion) is { } here && Parse(approvedVersion) is { } approved && Compare(here, approved) > 0;

    /// <summary>The numbers at the start, as in <c>v7.3.8 Beta 2</c>; null when there are none.</summary>
    private static List<int>? Parse(string? version)
    {
        string text = (version ?? string.Empty).Trim().TrimStart('v', 'V');
        int end = text.AsSpan().IndexOfAnyExcept(_versionCharacters);
        string numbers = (end < 0 ? text : text[..end]).Trim('.');

        List<int> parts = [];
        foreach (string part in numbers.Split('.'))
        {
            if (!int.TryParse(part, out int number))
            {
                return null;
            }

            parts.Add(number);
        }

        return parts;
    }

    /// <summary>A number that is not written counts as zero: <c>1.22</c> is <c>1.22.0</c>.</summary>
    private static int Compare(List<int> first, List<int> second)
    {
        for (int i = 0; i < Math.Max(first.Count, second.Count); i++)
        {
            int difference = first.ElementAtOrDefault(i).CompareTo(second.ElementAtOrDefault(i));
            if (difference != 0)
            {
                return difference;
            }
        }

        return 0;
    }
}
