using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

// Measure against the full client area in the same layout pass as the resize.
// There is no intermediate frame at the previous size. The photo retains its
// aspect ratio in Board.Camera, while the page stretches in both dimensions.
internal sealed class Workspace : Decorator
{
    readonly ScaleTransform scale = new ScaleTransform();
    internal Workspace(Grid content)
    {
        Child = content;
        ClipToBounds = true;
        content.RenderTransform = scale;
    }
    static double Zoom(Size viewport)
    {
        double factor = Math.Min(viewport.Width / 1170, viewport.Height / 700);
        if (factor <= 0 || double.IsInfinity(factor))
            return 1;
        return factor <= 1 ? factor : Math.Sqrt(factor);
    }
    static Size PageSize(Size viewport, double factor)
    {
        return new Size(Math.Ceiling(viewport.Width / factor), Math.Ceiling(viewport.Height / factor));
    }
    protected override Size MeasureOverride(Size available)
    {
        if (double.IsInfinity(available.Width))
            available.Width = 1170;
        if (double.IsInfinity(available.Height))
            available.Height = 700;
        Child.Measure(PageSize(available, Zoom(available)));
        return available;
    }
    protected override Size ArrangeOverride(Size size)
    {
        var factor = Zoom(size);
        scale.ScaleX = scale.ScaleY = factor;
        Child.Arrange(new Rect(PageSize(size, factor)));
        return size;
    }
}
