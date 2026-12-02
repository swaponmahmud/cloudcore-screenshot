using System.Windows;

namespace CloudCoreScreenshot;

[Flags]
internal enum SelectionGrip
{
    Move = 0,
    Left = 1,
    Top = 2,
    Right = 4,
    Bottom = 8
}

internal static class SelectionGeometry
{
    internal const double MinimumSize = 3;

    internal static Rect Drag(Rect start, SelectionGrip grip, Vector delta, Rect viewport)
    {
        if (grip == SelectionGrip.Move)
        {
            var x = Math.Clamp(start.X + delta.X, viewport.Left, viewport.Right - start.Width);
            var y = Math.Clamp(start.Y + delta.Y, viewport.Top, viewport.Bottom - start.Height);
            return new Rect(x, y, start.Width, start.Height);
        }

        var left = grip.HasFlag(SelectionGrip.Left)
            ? Math.Clamp(start.Left + delta.X, viewport.Left, start.Right - MinimumSize)
            : start.Left;
        var top = grip.HasFlag(SelectionGrip.Top)
            ? Math.Clamp(start.Top + delta.Y, viewport.Top, start.Bottom - MinimumSize)
            : start.Top;
        var right = grip.HasFlag(SelectionGrip.Right)
            ? Math.Clamp(start.Right + delta.X, start.Left + MinimumSize, viewport.Right)
            : start.Right;
        var bottom = grip.HasFlag(SelectionGrip.Bottom)
            ? Math.Clamp(start.Bottom + delta.Y, start.Top + MinimumSize, viewport.Bottom)
            : start.Bottom;
        return new Rect(left, top, right - left, bottom - top);
    }
}
