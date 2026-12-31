using System.Windows;
using System.Windows.Controls;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.App.Tests.Rendering;

/// <summary>D-OVERLAY-ATALHOS-SEM-ROLAGEM: a list longer than the panel moves around the selected row, and nothing goes past
/// the end of the panel.</summary>
[Collection(Sta.Collection)]
public sealed class OverlayLongListTests
{
    /// <summary>The notes the panel can show below a list; the longest one counts.</summary>
    private static readonly string[] _notes = ["Overlay.Note.NotPausedElevated", "Overlay.Windows.Block.HoldsStream"];

    /// <summary>Both languages, with and without texts 40% longer.</summary>
    private static readonly (string Language, bool Longer)[] _texts = [("pt-BR", false), ("pt-BR", true), ("en", false), ("en", true)];

    [Theory]
    [InlineData("Shortcuts")]
    [InlineData("Profiles")]
    [InlineData("Windows")]
    public void The_selected_row_is_on_the_panel_wherever_it_is(string screen)
    {
        const int Rows = 17;
        var wrong = Sta.Run(() => Enumerable.Range(0, Rows + 1).Where(down =>
        {
            var window = OverlayLayout.Open(screen, rows: Rows, down: down);
            string expected = "Row " + (Math.Min(down, Rows - 1) + 1);
            var selected = OverlayLayout.Rows(window).Single(row => row.BorderBrush == window.FindResource("Brush.Focus"));
            return !Texts(selected).Contains(expected) || Overflow(window) > 0;
        }).ToList());

        wrong.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(0, "▼")]
    [InlineData(8, "▲▼")]
    [InlineData(16, "▲")]
    public void The_arrows_show_where_there_are_more(int down, string arrows)
    {
        string shown = Sta.Run(() => string.Concat(
            OverlayLayout.Open("Shortcuts", rows: 17, down: down).PanelHost.Children.OfType<TextBlock>().Select(b => b.Text).Where(t => t is "▲" or "▼")));

        shown.ShouldBe(arrows);
    }

    [Fact]
    public void The_row_that_makes_a_profile_is_the_last_of_a_long_list()
    {
        var texts = Sta.Run(() => Texts(OverlayLayout.Rows(OverlayLayout.Open("ProfilesCreate", rows: 12, down: 12))[^1]));

        texts.ShouldContain("Fire TV");
    }

    /// <summary>Both languages, on the panel of a 1080 high screen: 768 wide is 16:9, also with texts 40% longer, and 576 is
    /// 4:3.</summary>
    [Theory]
    [InlineData("Shortcuts", 768)]
    [InlineData("Shortcuts", 576)]
    [InlineData("Profiles", 768)]
    [InlineData("Profiles", 576)]
    [InlineData("Windows", 768)]
    [InlineData("Windows", 576)]
    public void The_whole_tab_fits_with_the_longest_note(string screen, double width)
    {
        var over = Sta.Run(() =>
        {
            var found = new List<string>();
            foreach ((string language, bool longer) in _texts.Where(text => width == 768 || !text.Longer))
            {
                Sta.UseTexts(longer, language);
                string note = _notes.Select(key => (string)System.Windows.Application.Current.FindResource(key)).MaxBy(text => text.Length)!;
                var window = OverlayLayout.Open(screen, note: note, width: width, rows: 17, down: 8, language: language, longer: longer);
                if (Overflow(window) is > 0 and var pixels)
                {
                    found.Add($"{language} longer={longer}: {pixels:0}");
                }
            }

            return found;
        });

        over.ShouldBeEmpty();
    }

    /// <summary>How much of the tab is past the room above the hints.</summary>
    private static double Overflow(OverlayWindow window) =>
        window.PanelHost.Children.OfType<UIElement>().Sum(child => child.DesiredSize.Height)
        - (((FrameworkElement)window.PanelHost.Parent).ActualHeight - window.FooterHost.ActualHeight);

    private static List<string> Texts(DependencyObject root) => [.. Blocks(root).Select(b => b.Text)];

    private static IEnumerable<TextBlock> Blocks(DependencyObject root) =>
        LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>()
            .SelectMany(child => child is TextBlock block ? [block] : Blocks(child));
}
