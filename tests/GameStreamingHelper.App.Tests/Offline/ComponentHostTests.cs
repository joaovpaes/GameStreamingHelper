using GameStreamingHelper.App.Services;
using GameStreamingHelper.App.Tests.Rendering;
using GameStreamingHelper.Application.Tests.Components;
using GameStreamingHelper.Application.Tests.Setup;
using GameStreamingHelper.Application.Tests.Sunshine;
using GameStreamingHelper.Domain.Features;
using GameStreamingHelper.Domain.Settings;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.App.Tests.Offline;

/// <summary>E21d (ADR 0027): the app looking at the programs by itself.</summary>
[Collection(Sta.Collection)]
public sealed class ComponentHostTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "sh-components-" + Guid.NewGuid().ToString("N"));

    public ComponentHostTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task Opening_the_app_looks_at_nothing_yet()
    {
        await using var host = await AppHost.StartOfflineAsync(AppSettings.CreateDefault(), _folder);
        host.StartComponentWatch();
        host.Components.ShouldBeNull();

        host.PrepareComponents();
        host.StartComponentWatch();

        host.Components.ShouldNotBeNull().All.ShouldBeEmpty();
    }

    [Fact]
    public async Task Closing_the_app_does_not_wait_for_the_first_look()
    {
        var settings = AppSettings.CreateDefault();
        var host = await AppHost.StartOfflineAsync(settings with { Features = settings.Features.With(FeatureCatalog.ComponentsKey, true) }, _folder);
        FakeInstalled installed = [];
        var installer = new FakeInstaller(installed);
        host.UseComponents(installed, new FakeDownloads(), installer, installer, new FakePcSetup(installer, new FakeSunshine(string.Empty)), () => false);
        host.StartComponentWatch();

        // The first look comes 3 minutes after the app opens: closing must cut that wait short.
        await host.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);

        host.Components!.All.ShouldBeEmpty();
    }
}
