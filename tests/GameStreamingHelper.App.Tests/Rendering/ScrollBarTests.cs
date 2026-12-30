using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.App.Tests.Rendering;

/// <summary>E20a (P12): every scroll bar is the one of the design system. The one of Windows is always light, also over the dark theme.</summary>
[Collection(Sta.Collection)]
public sealed class ScrollBarTests
{
    [Theory]
    [InlineData("Dark", Orientation.Vertical)]
    [InlineData("Dark", Orientation.Horizontal)]
    [InlineData("Light", Orientation.Vertical)]
    [InlineData("Light", Orientation.Horizontal)]
    public void It_has_the_width_of_Windows_and_the_colors_of_the_theme(string theme, Orientation orientation)
    {
        var (thickness, thumb, stroke, targets, stops) = Sta.Run(() =>
        {
            Sta.UseTheme(theme);
            var bar = BarOf(Scroller(content: 2000), orientation);
            var track = (Track)bar.Template.FindName("PART_Track", bar);
            var shape = (Border)track.Thumb.Template.FindName("Shape", track.Thumb);
            return (
                orientation == Orientation.Vertical ? bar.ActualWidth : bar.ActualHeight,
                ((SolidColorBrush)shape.Background).Color,
                ((SolidColorBrush)bar.FindResource("Brush.ControlStroke")).Color,
                Parts(bar).OfType<RepeatButton>().Count(),
                Parts(bar).OfType<Control>().Count(part => part.IsTabStop && part.Focusable));
        });

        thickness.ShouldBe(orientation == Orientation.Vertical ? SystemParameters.VerticalScrollBarWidth : SystemParameters.HorizontalScrollBarHeight, "the content keeps its place");
        thumb.ShouldBe(stroke);
        targets.ShouldBe(2, "only the two sides of the thumb: no arrows");
        stops.ShouldBe(0, "the keyboard never stops at it");
    }

    [Fact]
    public void The_two_sides_of_the_thumb_scroll_a_page()
    {
        var (start, down, up) = Sta.Run(() =>
        {
            Sta.EnsureApplication();
            var scroller = Scroller(content: 2000);
            var sides = Parts(BarOf(scroller, Orientation.Vertical)).OfType<RepeatButton>().ToArray();
            double first = scroller.VerticalOffset;
            double after = Page(scroller, sides[1]);
            return (first, after, Page(scroller, sides[0]));
        });

        start.ShouldBe(0);
        down.ShouldBeGreaterThan(0);
        up.ShouldBe(0);
    }

    [Fact]
    public void What_fits_has_no_bar()
    {
        Sta.Run(() =>
        {
            Sta.EnsureApplication();
            var scroller = Scroller(content: 50);
            return (scroller.ComputedVerticalScrollBarVisibility, scroller.ComputedHorizontalScrollBarVisibility);
        }).ShouldBe((Visibility.Collapsed, Visibility.Collapsed));
    }

    private static double Page(ScrollViewer scroller, RepeatButton side)
    {
        ((System.Windows.Input.RoutedCommand)side.Command).Execute(null, side);
        scroller.UpdateLayout();
        return scroller.VerticalOffset;
    }

    private static ScrollViewer Scroller(double content)
    {
        var scroller = new ScrollViewer
        {
            Content = new Rectangle { Width = content, Height = content },
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        scroller.Measure(new Size(300, 200));
        scroller.Arrange(new Rect(0, 0, 300, 200));
        scroller.UpdateLayout();
        return scroller;
    }

    private static ScrollBar BarOf(ScrollViewer scroller, Orientation orientation) =>
        Parts(scroller).OfType<ScrollBar>().Single(bar => bar.Orientation == orientation);

    private static IEnumerable<DependencyObject> Parts(DependencyObject root)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var part in Parts(child))
            {
                yield return part;
            }
        }
    }
}
