using System.Windows;
using System.Windows.Ink;
using System.Windows.Input;
using Point = System.Windows.Point;

namespace CloudCoreScreenshot;

internal static class RectangleInk
{
    internal static Point[] Outline(Rect bounds) =>
        [bounds.TopLeft, bounds.TopRight, bounds.BottomRight, bounds.BottomLeft, bounds.TopLeft];

    internal static Stroke? Create(Rect bounds, DrawingAttributes attributes)
    {
        if (bounds.Width < SelectionGeometry.MinimumSize || bounds.Height < SelectionGeometry.MinimumSize)
            return null;

        var drawingAttributes = attributes.Clone();
        drawingAttributes.FitToCurve = false;
        return new Stroke(new StylusPointCollection(Outline(bounds)), drawingAttributes);
    }
}
