using GameStreamingHelper.Domain.Settings;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Domain.Tests.Settings;

public sealed class PlayniteSettingsTests
{
    [Fact]
    public void De_fabrica_nao_ha_pasta_escolhida()
    {
        AppSettings.CreateDefault().Playnite.Folder.ShouldBeNull();
    }
}
