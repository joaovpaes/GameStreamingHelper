using GameStreamingHelper.Domain.Components;
using GameStreamingHelper.Protocol;

namespace GameStreamingHelper.Application.Components;

/// <summary>Looks for the components on the PC. Only reads (P8).</summary>
public interface IInstalledComponents
{
    /// <summary>Null when it is not on the PC.</summary>
    InstalledComponent? Find(ComponentId id);
}
