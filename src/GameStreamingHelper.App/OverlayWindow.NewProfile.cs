using System.Windows.Controls;
using GameStreamingHelper.Application.Overlay;

namespace GameStreamingHelper.App;

/// <summary>"Create profile" for a device that has none (I42, addendum of
/// docs/adr/0023-salvar-no-perfil-pelo-overlay.md): the last row of the Profiles tab and the question.</summary>
public partial class OverlayWindow
{
    private Border BuildNewProfileRow(string device, bool selected)
    {
        var texts = new StackPanel();
        texts.Children.Add(Block(Text("Overlay.NewProfile.Row"), FS.Item, _text));
        texts.Children.Add(Block(device, FS.Body, _dim));
        return RowCard(texts, selected, available: true, "Icon.Add");
    }

    private bool RenderNewProfileConfirm(OverlayModel model)
    {
        if (model.NewProfile is not { } plan)
        {
            return false;
        }

        // Offered by the app to a new device (E26), B is a no for good: the text and the button say so.
        bool offered = model.NewProfileOffered;
        string key = offered ? "Overlay.NewDevice." : "Overlay.NewProfile.";
        string text = plan.BaseName is { } kept ? Fill(key + "TextWithBase", kept) : Text(key + "Text");

        var display = plan.Save.Profile.Display;
        var body = new StackPanel { Margin = Mar(0, 8, 0, 0) };
        if (offered)
        {
            // Nobody asked for this question: why it is there comes before the values, and wraps like the one of the desktop mode.
            body.SetResourceReference(WidthProperty, "Size.Modal");
            body.Children.Add(Block(text, FS.Body, _dim, margin: Mar(0, 0, 0, 16)));
        }

        body.Children.Add(ValueLine("Overlay.Adjust.Resolution", ValueText(display.Resolution, ResolutionText)));
        body.Children.Add(ValueLine("Overlay.Adjust.Hdr", ValueText(display.Hdr, value => HdrText(value))));
        body.Children.Add(ValueLine("Overlay.Adjust.Fps", ValueText(display.FpsLimit, value => FpsText(value))));
        if (plan.Save.FpsNoLimitSkipped)
        {
            body.Children.Add(Block(Text("Overlay.Adjust.Save.NoLimitSkipped"), FS.Body, _warn, margin: Mar(0, 8, 0, 0)));
        }

        ShowConfirm(
            "Icon.Add",
            Br("Brush.InfoTint"),
            _info,
            Fill(key + "Title", plan.Save.Profile.Name),
            offered ? null : text,
            body,
            Text("Overlay.NewProfile.Confirm"),
            Text(offered ? "Overlay.NewDevice.Decline" : "Overlay.Confirm.Cancel"));
        return true;
    }

    private TextBlock ValueLine(string labelKey, string value) =>
        Block(Text(labelKey) + ": " + value, FS.Item, _text, margin: Mar(0, 2, 0, 2));
}
