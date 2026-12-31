namespace GameStreamingHelper.Application.Overlay;

/// <summary>The part of a long list the overlay's panel shows (docs/adr/0021-tela-janelas-do-overlay.md): the panel does not
/// scroll, so the list moves around the selected row.</summary>
/// <param name="First">The first row on show.</param>
/// <param name="End">One past the last row on show.</param>
/// <param name="Count">How many rows the whole list has.</param>
public readonly record struct VisibleRows(int First, int End, int Count)
{
    /// <summary>How many rows of two lines fit on the panel, with the chips, both arrows, the longest note and the hints
    /// (<c>OverlayLongListTests</c> measures it).</summary>
    public const int Fit = 7;

    public bool MoreAbove => First > 0;

    public bool MoreBelow => End < Count;

    /// <summary>The rows to show of a list of <paramref name="count"/> with <paramref name="selected"/> always among them.</summary>
    public static VisibleRows Around(int selected, int count)
    {
        int first = Math.Clamp(selected - (Fit / 2), 0, Math.Max(0, count - Fit));
        return new VisibleRows(first, Math.Min(count, first + Fit), count);
    }
}
