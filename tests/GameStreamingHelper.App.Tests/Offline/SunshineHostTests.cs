using GameStreamingHelper.App.Services;
using GameStreamingHelper.App.Tests.Rendering;
using GameStreamingHelper.Domain.Features;
using GameStreamingHelper.Domain.Programs;
using GameStreamingHelper.Domain.Settings;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.App.Tests.Offline;

/// <summary>E52c (ADR 0027): the app and the Sunshine of the PC. It only reads.</summary>
[Collection(Sta.Collection)]
public sealed class SunshineHostTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "sh-sunshine-" + Guid.NewGuid().ToString("N"));

    public SunshineHostTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task Opening_the_app_reads_nothing_yet()
    {
        await using var host = await AppHost.StartOfflineAsync(AppSettings.CreateDefault(), _folder);
        host.LookAtSunshine();
        host.Sunshine.ShouldBeNull();

        host.PrepareSunshine();
        host.LookAtSunshine();

        host.Sunshine.ShouldNotBeNull().State.ShouldBeNull("the switch is off");
    }

    [Fact]
    public async Task The_real_look_only_reads_and_always_ends_in_a_state()
    {
        var settings = AppSettings.CreateDefault();
        await using var host = await AppHost.StartOfflineAsync(settings with { Features = settings.Features.With(FeatureCatalog.SunshineSetupKey, true) }, _folder);
        host.PrepareSunshine();

        host.Sunshine!.Look();

        host.Sunshine.State.ShouldNotBeNull().Answer.ShouldBeNull();
        host.FixedPrograms.FixedFolder.ShouldBe(Path.Combine(_folder, FixedProgramRule.FolderName));
    }
}
