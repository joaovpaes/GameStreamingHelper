using GameStreamingHelper.Application.Session;

namespace GameStreamingHelper.Infrastructure.Display;

/// <summary>A display mode as Windows reports it.</summary>
public readonly record struct DisplayMode(int Width, int Height, int RefreshRateHz);

/// <summary>
/// Reads and sets the primary display's mode. The real one is
/// <see cref="WindowsDisplayModeAccess"/>; tests hand <see cref="PrimaryDisplayModule"/> a fake
/// so the timing between changes can be checked without touching the screen.
/// </summary>
public interface IDisplayModeAccess
{
    /// <exception cref="InvalidOperationException">The mode could not be read.</exception>
    DisplayMode ReadCurrent();

    /// <summary>The mode Windows has saved and goes back to by itself: the user's own, never the one of the stream.</summary>
    /// <exception cref="InvalidOperationException">The mode could not be read.</exception>
    DisplayMode ReadSaved();

    /// <summary>Sets the mode for this Windows session only and reads it back.</summary>
    ApplyOutcome Change(int width, int height, int refreshRateHz);
}
