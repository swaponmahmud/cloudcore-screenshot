using System.Windows;
using System.Windows.Ink;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Size = System.Windows.Size;

namespace CloudCoreScreenshot;

internal static class SelectionImage
{
    internal static BitmapSource Create(BitmapSource screenshot, Int32Rect pixels, Size selectionSize, StrokeCollection strokes)
    {
        var crop = new CroppedBitmap(screenshot, pixels);
        crop.Freeze();
        if (strokes.Count == 0)
            return crop;

        var drawing = new DrawingVisual();
        using (var context = drawing.RenderOpen())
        {
            context.DrawImage(crop, new Rect(0, 0, pixels.Width, pixels.Height));
            // Ink coordinates are relative to the selection in WPF units.
            context.PushTransform(new ScaleTransform(pixels.Width / selectionSize.Width, pixels.Height / selectionSize.Height));
            strokes.Draw(context);
            context.Pop();
        }

        var image = new RenderTargetBitmap(pixels.Width, pixels.Height, 96, 96, PixelFormats.Pbgra32);
        image.Render(drawing);
        image.Freeze();
        return image;
    }
}
