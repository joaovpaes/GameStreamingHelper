using System.Globalization;
using System.Windows.Controls;
using GameStreamingHelper.Application.Controller;
using GameStreamingHelper.Application.Devices;
using Orientation = System.Windows.Controls.Orientation;

namespace GameStreamingHelper.App;

/// <summary>The "new device" look of the alert window (E26, addendum E26 of docs/adr/0023-salvar-no-perfil-pelo-overlay.md):
/// the device's name and the combo that opens the overlay, where the question is.</summary>
public partial class CloseGameAlertWindow
{
    internal void RenderNewDevice(NewDeviceCard card)
    {
        var glyphs = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = System.Windows.VerticalAlignment.Center };
        glyphs.SetResourceReference(MarginProperty, "Space.Inline");
        ControllerGlyphs.Show(glyphs, ComboCheck.Split(card.Combo), button => Text("Button." + button), compact: true);

        // Wraps between the groups, never inside one, as in the hint of closing the game.
        var hint = new WrapPanel();
        hint.SetResourceReference(MarginProperty, "Space.Top.4");
        hint.Children.Add(Caption(Text("NewDeviceCard.Hold")));
        hint.Children.Add(glyphs);
        hint.Children.Add(Caption(Format("NewDeviceCard.HoldEnd", (card.HoldMs / 1000.0).ToString("0.#", CultureInfo.CurrentCulture))));

        Draw(Format("NewDeviceCard.Title", card.Device), _text, "Brush.InfoTint", Br("Brush.Info"), null, hint, "Icon.Devices");
    }
}
