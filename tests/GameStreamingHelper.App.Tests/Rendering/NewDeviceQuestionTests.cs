using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GameStreamingHelper.Application.Overlay;
using GameStreamingHelper.Domain.Session;
using GameStreamingHelper.Domain.Settings;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.App.Tests.Rendering;

/// <summary>E26: the question the overlay opens with for a device without a profile says that no is for good and where to
/// find it later (addendum E26 of docs/adr/0023-salvar-no-perfil-pelo-overlay.md).</summary>
[Collection(Sta.Collection)]
public sealed class NewDeviceQuestionTests
{
    [Theory]
    [InlineData("pt-BR", false)]
    [InlineData("pt-BR", true)]
    [InlineData("en", false)]
    public void It_says_what_each_button_does_and_fits(string language, bool longer)
    {
        var seen = Sta.Run(() =>
        {
            var window = Ask("Notebook do escritório", language, longer);
            string Text(string key, string fill) => ((string)System.Windows.Application.Current.FindResource(key)).Replace("{0}", fill, StringComparison.Ordinal);
            return (
                Texts: Blocks(window.ConfirmCard).Select(block => block.Text).ToList(),
                Expected: new[]
                {
                    Text("Overlay.NewDevice.Title", "Notebook do escritório"),
                    Text("Overlay.NewDevice.TextWithBase", "TV 4K"),
                    Text("Overlay.NewProfile.Confirm", string.Empty),
                    Text("Overlay.NewDevice.Decline", string.Empty),
                },
                Clipped: VisualRules.ClippedTexts(window.ConfirmCard),
                Height: window.ConfirmCard.ActualHeight);
        });

        seen.Expected.ShouldBeSubsetOf(seen.Texts);
        seen.Clipped.ShouldBeEmpty();
        seen.Height.ShouldBeInRange(1, 1080);
    }

    [Theory]
    [InlineData(96)]
    [InlineData(144)]
    public void It_matches_its_reference_picture(int dpi)
    {
        string? problem = Sta.Run(() =>
        {
            var card = Ask("Fire TV", "en", longer: false).ConfirmCard;

            // The shadow goes past the card: with it the drawing would be squeezed into the card's size.
            card.Effect = null;
            return ReferencePictures.Compare($"overlay-newdevice-dark-{dpi * 100 / 96}", OverlayLayout.Draw(card, dpi));
        });

        (problem ?? string.Empty).ShouldBeEmpty();
    }

    // The note is said on the home screen, also in the narrowest panel.
    [Theory]
    [InlineData("pt-BR")]
    [InlineData("en")]
    public void The_note_after_a_no_fits(string language)
    {
        var clipped = Sta.Run(() =>
        {
            Sta.UseTexts(longer: false, language);
            string text = (string)System.Windows.Application.Current.FindResource("Overlay.NewDevice.Declined");
            return VisualRules.ClippedTexts(OverlayLayout.Open("Home", note: text, width: 512).PanelBorder);
        });

        clipped.ShouldBeEmpty();
    }

    private static OverlayWindow Ask(string device, string language, bool longer)
    {
        Sta.UseTheme("Dark");
        Sta.UseTexts(longer, language);
        ClientProfile[] profiles = [ProfileForm.BlankForDevice("TV 4K") with { Id = "tv-4k" }];
        var client = new ClientRequest { Name = device };
        var model = new OverlayModel();
        model.Configure(
            new ProfilesModel(profiles, client, "tv-4k", "tv-4k"),
            new AdjustModel(ActiveEnvironment.FromProfile(profiles[0], client), profiles, client, []));
        model.ConfigureNewProfile("tv-4k");
        model.OfferNewProfile().ShouldBeTrue();

        var window = new OverlayWindow();
        window.ConfirmLayer.LayoutTransform = Transform.Identity;
        window.Render(model, new OverlayView("Streaming to Fire TV", false, null, OverlayNoteKind.Ok, false, true, true, null, null, null));
        var content = (FrameworkElement)window.Content;
        content.Measure(new Size(1920, 1080));
        content.Arrange(new Rect(0, 0, 1920, 1080));
        content.UpdateLayout();
        window.ConfirmLayer.Visibility.ShouldBe(Visibility.Visible);
        return window;
    }

    private static List<TextBlock> Blocks(DependencyObject node)
    {
        var found = new List<TextBlock>();
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
        {
            var child = VisualTreeHelper.GetChild(node, i);
            if (child is TextBlock { Text.Length: > 0 } block)
            {
                found.Add(block);
            }

            found.AddRange(Blocks(child));
        }

        return found;
    }
}
