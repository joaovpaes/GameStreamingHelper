using GameStreamingHelper.App.Services;
using GameStreamingHelper.Application.Overlay;
using GameStreamingHelper.Application.Session;
using GameStreamingHelper.Application.Tests.Session;
using GameStreamingHelper.Domain.Features;
using GameStreamingHelper.Domain.Settings;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.App.Tests.Offline;

/// <summary>
/// E37a (ADR 0048): the app host can be built "offline" for the UI tests. It reads and writes only the folder it is
/// given, starts nothing that listens or watches (no pipe, no log reader, no controller, no audio), and never
/// touches the user's settings.json, snapshot or devices list.
/// </summary>
public sealed class OfflineHostTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "sh-offline-" + Guid.NewGuid().ToString("N"));

    public OfflineHostTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task The_host_starts_with_the_settings_it_was_given_and_no_problems()
    {
        var settings = AppSettings.CreateDefault() with { Language = "pt-BR" };

        await using var host = await AppHost.StartOfflineAsync(settings, _folder);

        host.Settings.Current.Language.ShouldBe("pt-BR");
        host.StartupProblems.ShouldBeEmpty();
        host.LogMonitorRunning.ShouldBeFalse();
    }

    [Fact]
    public async Task With_nothing_in_the_folder_the_panel_says_there_is_no_session()
    {
        await using var host = await AppHost.StartOfflineAsync(AppSettings.CreateDefault(), _folder);

        var status = await host.Status.ReadAsync(CancellationToken.None);

        status.Kind.ShouldBe(SessionStatusKind.Idle);
    }

    [Fact]
    public async Task Saving_a_change_writes_inside_the_folder_only()
    {
        await using var host = await AppHost.StartOfflineAsync(AppSettings.CreateDefault(), _folder);

        await host.UpdateSettingsAsync(s => s with { Language = "en" }, CancellationToken.None);

        File.Exists(Path.Combine(_folder, "settings.json")).ShouldBeTrue();
        host.Settings.Current.Language.ShouldBe("en");
        host.SettingsFile.ShouldStartWith(_folder);
    }

    [Fact]
    public async Task The_default_paths_are_still_the_users_own()
    {
        // The offline start must not move the app's real paths: they stay under the user's LocalAppData.
        AppHost.SettingsPath.ShouldEndWith(Path.Combine("GameStreamingHelper", "settings.json"));
        await using var host = await AppHost.StartOfflineAsync(AppSettings.CreateDefault(), _folder);
        host.SettingsFile.ShouldNotBe(AppHost.SettingsPath);
    }

    // E26: the overlay asks the host for the offer, and the switch of the General screen decides at once.
    [Fact]
    public async Task A_new_device_is_offered_a_profile_only_with_the_switch_on()
    {
        var settings = AppSettings.CreateDefault();
        await using var host = await AppHost.StartOfflineAsync(settings with { Features = settings.Features.With(FeatureCatalog.OfferProfileKey, false) }, _folder);
        await host.Devices.RecordConnectionAsync("Fire TV", "TV", default, TestContext.Current.CancellationToken);
        host.NewDevice.StreamStarting("Fire TV");
        host.NewDevice.Device.ShouldBeNull();

        await host.UpdateSettingsAsync(s => s with { Features = s.Features.With(FeatureCatalog.OfferProfileKey, true) }, TestContext.Current.CancellationToken);

        ((IOverlayServices)host).NewDevice!.Device.ShouldBe("Fire TV");
    }

    [Fact]
    public async Task The_offline_log_is_the_one_given()
    {
        var log = new ListDiagnosticLog();

        await using var host = await AppHost.StartOfflineAsync(AppSettings.CreateDefault(), _folder, log);

        log.Entries.ShouldContain(e => e.Area == "app");
    }
}
