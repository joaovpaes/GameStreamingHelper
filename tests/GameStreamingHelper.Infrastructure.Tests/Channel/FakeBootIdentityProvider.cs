using GameStreamingHelper.Application.Session;
using GameStreamingHelper.Domain.Session;

namespace GameStreamingHelper.Infrastructure.Tests.Channel;

internal sealed class FakeBootIdentityProvider : IBootIdentityProvider
{
    public BootIdentity? GetCurrent() => BootIdentity.Unknown;
}
