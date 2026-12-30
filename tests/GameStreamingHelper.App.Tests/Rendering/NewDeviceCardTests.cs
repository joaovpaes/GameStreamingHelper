using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using GameStreamingHelper.App.Services;
using GameStreamingHelper.App.Tests.Overlay;
using GameStreamingHelper.Application.Devices;
using GameStreamingHelper.Application.Diagnostics;
using GameStreamingHelper.Application.Session;
using GameStreamingHelper.Application.Settings;
using GameStreamingHelper.Application.Tests.Settings;
using GameStreamingHelper.Domain.Features;
using GameStreamingHelper.Domain.Gamepad;
using GameStreamingHelper.Domain.Session;
using GameStreamingHelper.Domain.Settings;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.App.Tests.Rendering;

/// <summary>E26: the card about the new device, in its real window (addendum E26 of
/// docs/adr/0023-salvar-no-perfil-pelo-overlay.md).</summary>
[Collection(Sta.Collection)]
public sealed class NewDeviceCardTests : IDisposable
{
    private readonly string _folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "sh-newdevice-" + Guid.NewGuid().ToString("N"));

    public NewDeviceCardTests() => System.IO.Directory.CreateDirectory(_folder);

    public void Dispose() => System.IO.Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task The_window_comes_leaves_with_the_overlay_and_says_so()
    {
        ClientProfile profile = ProfileForm.BlankForDevice("TV") with { Id = "tv" };
        var settings = new CurrentSettingsHolder(new AppSettings { SchemaVersion = 1, Profiles = [profile] });
        using var devices = new DeviceRegistry(new FakeSettingsFileStore(), "devices.json");
        await devices.RecordConnectionAsync("Fire TV", "TV", default, TestContext.Current.CancellationToken);
        var offer = new NewDeviceOffer(devices, settings, () => true, NullDiagnosticLog.Instance);
        offer.StreamStarting("Fire TV");
        var live = new LiveSessionOwner(NullDiagnosticLog.Instance);

        var seen = Sta.Run(() =>
        {
            Sta.UseTheme("Dark");
            Sta.UseTexts(longer: false);
            var notice = new NewDeviceNotice(offer, new FakeGamepad { Connected = true }, settings, () => false, TimeProvider.System, NullDiagnosticLog.Instance);
            var host = new NewDeviceCardHost(notice, live);
            var found = new List<(LiveScreens Screens, int Windows)>();
            live.StreamStarting("Fire TV", "TV", curtain: false);
            live.ProfileApplied();
            Action[] steps =
            [
                () => host.StreamStarted(profile), host.Step, host.Step, host.OverlayAsked, host.Step,
                () => host.StreamStarted(profile), host.Step, host.StreamEnded,
                () => host.StreamStarted(profile), host.Step, host.Close,
            ];
            foreach (Action step in steps)
            {
                step();
                found.Add((live.Current.Screens, Cards()));
            }

            return found;
        });

        var none = (LiveScreens.None, 0);
        var card = (LiveScreens.NewDevice, 1);
        seen.ShouldBe([none, card, card, none, none, none, card, none, none, card, (LiveScreens.NewDevice, 0)]);
    }

    // The app's own wiring: the host asks the offer of the app, and its overlay takes the card down.
    [Fact]
    public async Task The_app_makes_the_card_from_its_own_offer()
    {
        AppSettings settings = AppSettings.CreateDefault();
        settings = settings with { Features = settings.Features.With(FeatureCatalog.OfferProfileKey, true) };
        await using var app = await AppHost.StartOfflineAsync(settings, _folder);
        await app.Devices.RecordConnectionAsync("Fire TV", "TV", default, TestContext.Current.CancellationToken);
        app.NewDevice.StreamStarting("Fire TV");

        var watching = Sta.Run(() =>
        {
            Sta.EnsureApplication();
            var host = new NewDeviceCardHost(app, Dispatcher.CurrentDispatcher);
            host.StreamStarted(ProfileForm.BlankForDevice("TV"));
            bool before = host.IsWatching;
            app.RequestOverlay();
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Background);
            bool after = host.IsWatching;
            host.Close();
            return (before, after);
        });

        watching.ShouldBe((true, false));
    }

    [Theory]
    [InlineData("pt-BR", 96)]
    [InlineData("en", 144)]
    public void It_matches_its_reference_picture(string language, int dpi)
    {
        string? problem = Sta.Run(() =>
        {
            Sta.UseTheme("Dark");
            Sta.UseTexts(longer: false, language);
            var window = new CloseGameAlertWindow();
            window.RenderNewDevice(new NewDeviceCard("Fire TV", GamepadButtons.LeftThumb | GamepadButtons.RightThumb, 3_000));
            var card = (Border)window.Content;
            card.LayoutTransform = Transform.Identity;
            card.Effect = null;
            card.Measure(new Size(1920, 1080));
            card.Arrange(new Rect(card.DesiredSize));
            card.UpdateLayout();
            return ReferencePictures.Compare($"card-newdevice-dark-{dpi * 100 / 96}", OverlayLayout.Draw(card, dpi));
        });

        (problem ?? string.Empty).ShouldBeEmpty();
    }

    private static int Cards() => PresentationSource.CurrentSources.OfType<HwndSource>()
        .Count(source => source.Dispatcher == Dispatcher.CurrentDispatcher && source.RootVisual is CloseGameAlertWindow);
}
