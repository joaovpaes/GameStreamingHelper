using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using GameStreamingHelper.Infrastructure.Display;

namespace GameStreamingHelper.App;

/// <summary>The ring that turns while something is being looked for. It only moves while it shows, and stays still when Windows
/// asks for fewer animations.</summary>
internal sealed class LoadingRing : Decorator
{
    private static readonly TimeSpan _turn = TimeSpan.FromSeconds(1);

    private readonly RotateTransform _angle = new();

    /// <summary>The size of the design system; whoever puts it on a larger screen gives another.</summary>
    public LoadingRing()
    {
        var ring = new Ellipse { StrokeDashArray = [18, 6], RenderTransform = _angle, RenderTransformOrigin = new System.Windows.Point(0.5, 0.5) };
        ring.SetResourceReference(Shape.StrokeProperty, "Brush.Accent");
        ring.SetResourceReference(Shape.StrokeThicknessProperty, "Line.Width");
        Child = ring;
        SetResourceReference(WidthProperty, "Size.NavIcon");
        SetResourceReference(HeightProperty, "Size.NavIcon");
        IsVisibleChanged += (_, _) => Turn();
    }

    private void Turn()
    {
        DoubleAnimation? loop = null;
        if (IsVisible && SystemParameters.ClientAreaAnimation)
        {
            loop = new DoubleAnimation(0, 360, _turn) { RepeatBehavior = RepeatBehavior.Forever };
            Timeline.SetDesiredFrameRate(loop, Math.Max(60, WindowsScreenResolutions.RefreshRate()));
        }

        _angle.BeginAnimation(RotateTransform.AngleProperty, loop);
    }
}
