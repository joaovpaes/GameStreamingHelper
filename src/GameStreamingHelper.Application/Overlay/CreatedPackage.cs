using GameStreamingHelper.Domain.Diagnostics;

namespace GameStreamingHelper.Application.Overlay;

/// <summary>A diagnostic package written to disk and what was hidden in it.</summary>
public sealed record CreatedPackage(string Path, HiddenCounts Hidden);
