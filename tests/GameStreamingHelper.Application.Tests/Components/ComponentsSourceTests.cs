using GameStreamingHelper.Application.Components;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Domain.Components;
using GameStreamingHelper.Protocol;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Components;

/// <summary>E21a: the diagnostic package says where each component stands.</summary>
public sealed class ComponentsSourceTests
{
    [Fact]
    public async Task O_pacote_diz_em_que_pe_esta_cada_componente()
    {
        var installed = new FakeInstalled
        {
            [ComponentId.Sunshine] = new InstalledComponent("2025.924.154138", CanUpdate: false),
            [ComponentId.ViGEmBus] = new InstalledComponent(null),
            [ComponentId.Rtss] = new InstalledComponent("7.3.6"),
        };

        var result = await new ComponentsSource(installed).CollectAsync(
            new DiagnosticWindow(DateTime.MinValue, DateTime.MaxValue), TestContext.Current.CancellationToken);

        result.HasLog.ShouldBeFalse();
        result.Environment.ShouldBe(
        [
            $"component Playnite: Missing · installed none · approved {ApprovedComponents.Playnite.Version}",
            $"component Sunshine: ByHand · installed 2025.924.154138 · approved {ApprovedComponents.Sunshine.Version}",
            $"component ViGEmBus: Unreadable · installed unknown · approved {ApprovedComponents.ViGEmBus.Version}",
            $"component Rtss: Old · installed 7.3.6 · approved {ApprovedComponents.Rtss.Version}",
        ]);
    }

    private sealed class FakeInstalled : Dictionary<ComponentId, InstalledComponent>, IInstalledComponents
    {
        public InstalledComponent? Find(ComponentId id) => TryGetValue(id, out var found) ? found : null;
    }
}
