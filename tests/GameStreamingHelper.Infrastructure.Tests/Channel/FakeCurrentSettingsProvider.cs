using GameStreamingHelper.Application.Channel;
using GameStreamingHelper.Domain.Settings;

namespace GameStreamingHelper.Infrastructure.Tests.Channel;

internal sealed class FakeCurrentSettingsProvider(AppSettings settings) : ICurrentSettingsProvider
{
    public AppSettings Current { get; } = settings;
}
