namespace GameStreamingHelper.Domain.Monitoring;

/// <summary>Which video encoder Sunshine uses, from its own log: a PC can have cards of two brands, and only Sunshine knows which one it took.</summary>
public static class SunshineEncoderRule
{
    // As Sunshine writes it when an encoder worked, with its name for the brand: nvenc, quicksync, amdvce or software.
    private const string Found = "Found H.264 encoder: ";
    private const string Amd = "amdvce";

    /// <summary>Whether the last encoder it found is the one of AMD; false when it says nothing.</summary>
    /// <param name="lines">Lines of <c>sunshine.log</c>, in order.</param>
    public static bool IsAmd(IEnumerable<string> lines) => EncoderOf(lines) == Amd;

    /// <summary>Its name for the last encoder it found; null when it says nothing.</summary>
    /// <param name="lines">Lines of <c>sunshine.log</c>, in order.</param>
    public static string? EncoderOf(IEnumerable<string> lines)
    {
        string? line = lines.LastOrDefault(line => line.Contains(Found, StringComparison.Ordinal))?.TrimEnd();
        int open = line?.LastIndexOf('[') ?? -1;
        return open >= 0 && line!.EndsWith(']') ? line[(open + 1)..^1] : null;
    }
}
