using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CloudCoreScreenshot;

internal static class Program
{
    private const string Publisher = "CloudCoreSoft";

    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Length < 3)
            throw new ArgumentException("Pass the About PNG output path, published app EXE, and Setup EXE.");

        new App().InitializeComponent();
        var about = new AboutWindow();
        var publisherText = (TextBlock)about.FindName("PublisherText");
        var website = (Hyperlink)about.FindName("PublisherWebsite");
        Require(publisherText.Text == $"Publisher: {Publisher}", "The About publisher is incorrect.");
        Require(website.NavigateUri.AbsoluteUri == "https://cloudcoresoft.com/", "The About publisher URL is incorrect.");
        Require(about.Icon is BitmapSource { PixelWidth: 512, PixelHeight: 512 }, "The About icon did not load.");
        RenderAbout(about, args[0]);
        foreach (var executable in args.Skip(1))
            Require(FileVersionInfo.GetVersionInfo(executable).CompanyName == Publisher, $"Incorrect publisher on {executable}.");
        Console.WriteLine("PASS About publisher, website, and packaged executable publisher");

        var screenshot = BitmapSource.Create(80, 60, 120, 120, PixelFormats.Bgr32, null,
            Enumerable.Repeat((byte)255, 80 * 60 * 4).ToArray(), 80 * 4);
        var overlay = new SelectionWindow(screenshot);
        var toolbar = (Border)overlay.FindName("ActionPanel");
        toolbar.Visibility = Visibility.Visible;
        toolbar.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var viewport = new Rect(0, 0, 1920, 1080);
        var toolbarOrigin = SelectionWindow.GetActionPanelPosition(viewport, viewport, toolbar.DesiredSize);
        Require(viewport.Contains(new Rect(toolbarOrigin, toolbar.DesiredSize)), "Full-screen selection toolbar was clipped.");
        var saveButtons = ((StackPanel)toolbar.Child).Children.OfType<Button>()
            .Where(button => AutomationProperties.GetName(button).StartsWith("Save", StringComparison.Ordinal))
            .ToArray();
        Require(saveButtons.Length == 1 && saveButtons[0] == overlay.FindName("SaveAsButton"),
            "The toolbar should offer one Save As button.");

        var pen = (Button)overlay.FindName("PenButton");
        var ink = (InkCanvas)overlay.FindName("SelectionInk");
        Require(!ink.IsHitTestVisible && ink.EditingMode == InkCanvasEditingMode.None, "Ink must be inactive at startup.");
        pen.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Require(ink.IsHitTestVisible && ink.EditingMode == InkCanvasEditingMode.Ink &&
            AutomationProperties.GetName(pen) == "Turn off pen", "Pen mode must enable drawing.");

        var crop = new Int32Rect(10, 12, 40, 30);
        var selection = new Size(20, 15);
        var unmarked = SelectionImage.Create(screenshot, crop, selection, ink.Strokes);
        Require(unmarked is CroppedBitmap, "Without ink, use the original crop path.");

        ink.Strokes.Add(new Stroke(new StylusPointCollection([new StylusPoint(-6, 7), new StylusPoint(24, 7)]),
            ink.DefaultDrawingAttributes.Clone()));
        pen.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Require(!ink.IsHitTestVisible && ink.EditingMode == InkCanvasEditingMode.None && ink.Strokes.Count == 1,
            "Turning the pen off must keep marks.");

        var marked = SelectionImage.Create(screenshot, crop, selection, ink.Strokes);
        CheckMarkedImage(marked, "clipboard bitmap");
        VerifySaveFormats(marked);
        Console.WriteLine("PASS full-screen toolbar, pen toggle, original-pixel crop, and ink in clipboard/PNG/JPG");

        VerifySelectionEditing(screenshot);
        VerifyRectangleColors(screenshot);
    }

    private static void VerifySaveFormats(BitmapSource marked)
    {
        var dialog = ScreenshotSave.CreateDialog();
        var filters = dialog.Filter.Split('|');
        Require(dialog.Title == "Save As" && filters.Length == 4 && filters[1] == "*.png" && filters[3] == "*.jpg;*.jpeg" &&
                dialog.FilterIndex == 1 && dialog.AddExtension && dialog.OverwritePrompt &&
                dialog.InitialDirectory == Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            "Save As must offer PNG and JPEG and default to the Desktop with safe overwrite handling.");

        var png = ScreenshotSave.CreateEncoder("Capture.png", 1);
        var jpeg = ScreenshotSave.CreateEncoder("Capture.JPEG", 2);
        Require(png is PngBitmapEncoder && jpeg is JpegBitmapEncoder { QualityLevel: 94 } &&
                ScreenshotSave.CreateEncoder("Capture.jpg", 2) is JpegBitmapEncoder,
            "The chosen file format must select the matching encoder.");
        Require(ScreenshotSave.CreateEncoder("Capture.jpg", 1) is null &&
                ScreenshotSave.CreateEncoder("Capture.png", 2) is null &&
                ScreenshotSave.CreateEncoder("Capture.webp", 2) is null,
            "A conflicting extension must keep the Save As dialog open.");

        CheckMarkedImage(RoundTrip(marked, png!), "Save As PNG");
        CheckMarkedImage(RoundTrip(marked, jpeg!), "Save As JPEG");
        Console.WriteLine("PASS a single Save As button, both format choices, and encoded images with marks");
    }

    private static void VerifySelectionEditing(BitmapSource screenshot)
    {
        var start = new Rect(16, 12, 32, 30);
        var viewport = new Rect(0, 0, 80, 60);
        Require(SelectionGeometry.Drag(start, SelectionGrip.Move, new Vector(-30, 99), viewport) ==
            new Rect(0, 30, 32, 30), "Moving must preserve size and clamp to the desktop.");
        Require(SelectionGeometry.Drag(start, SelectionGrip.Right, new Vector(90, 90), viewport) ==
            new Rect(16, 12, 64, 30), "Resizing an edge must clamp it without moving the other edges.");
        Require(SelectionGeometry.Drag(start, SelectionGrip.Top | SelectionGrip.Left, new Vector(-6, -4), viewport) ==
            new Rect(10, 8, 38, 34), "Resizing a corner must preserve the opposite corner.");
        Require(SelectionGeometry.Drag(start, SelectionGrip.Bottom | SelectionGrip.Right, new Vector(-50, -50), viewport) ==
            new Rect(16, 12, 3, 3), "Dragging through the opposite corner must keep a selectable area.");
        Require(SelectionGeometry.Drag(viewport, SelectionGrip.Bottom | SelectionGrip.Right, new Vector(-10, -8), viewport) ==
            new Rect(0, 0, 70, 52), "A full-desktop selection must be resizable inward.");

        var overlay = new SelectionWindow(screenshot);
        var root = (FrameworkElement)overlay.Content;
        var grips = (Canvas)overlay.FindName("SelectionGrips");
        var ink = (InkCanvas)overlay.FindName("SelectionInk");
        overlay.Content = null;
        using var hiddenHost = new HwndSource(new HwndSourceParameters("Selection input test", 80, 60));
        hiddenHost.RootVisual = root;
        grips.Visibility = Visibility.Visible;
        ink.Visibility = Visibility.Visible;
        overlay.SetSelection(start);
        root.Measure(viewport.Size);
        root.Arrange(viewport);
        root.UpdateLayout();

        Thumb? ThumbAt(Point point)
        {
            var hit = root.InputHitTest(point) as DependencyObject;
            while (hit is Visual visual && hit is not Thumb)
                hit = VisualTreeHelper.GetParent(visual);
            return hit as Thumb;
        }

        var center = new Point(31, 27);
        var corner = new Point(17, 13);
        var edge = new Point(47, 27);
        Require(ThumbAt(center) == overlay.FindName("MoveGrip"), "Dragging the selection interior must move it.");
        Require(ThumbAt(corner) == overlay.FindName("TopLeftGrip"), "The corner grip must take priority over the move surface.");
        Require(ThumbAt(edge) == overlay.FindName("RightGrip"), "The right edge must have a resize target.");

        var pen = (Button)overlay.FindName("PenButton");
        pen.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Require(ThumbAt(center) is null && ThumbAt(corner) == overlay.FindName("TopLeftGrip"),
            "Pen mode must leave the selection interior available for drawing and keep the resize grips active.");
        var rectangle = (Button)overlay.FindName("RectangleButton");
        rectangle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Require(ink.IsHitTestVisible && ink.EditingMode == InkCanvasEditingMode.None &&
                ThumbAt(center) is null && ThumbAt(corner) == overlay.FindName("TopLeftGrip"),
            "Rectangle mode must use the selection interior while preserving the resize grips.");
        rectangle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Require(ThumbAt(center) == overlay.FindName("MoveGrip"), "Turning off Rectangle must restore movement.");

        ink.Strokes.Add(new Stroke(new StylusPointCollection([new StylusPoint(12, 12), new StylusPoint(21, 12)]),
            ink.DefaultDrawingAttributes.Clone()));
        var newBounds = new Rect(20, 16, 36, 34);
        overlay.SetSelection(newBounds);
        Require(ink.Strokes[0].StylusPoints[0].ToPoint() == new Point(8, 8), "Ink moved away from the captured content.");
        var image = SelectionImage.Create(screenshot, new Int32Rect(20, 16, 36, 34), newBounds.Size, ink.Strokes);
        var sample = new byte[4];
        image.CopyPixels(new Int32Rect(10, 8, 1, 1), sample, 4, 0);
        Require(image.PixelWidth == 36 && image.PixelHeight == 34 && sample[2] > 230 && sample[1] < 90,
            "The adjusted export missed the mark or used the wrong bounds.");
        Console.WriteLine("PASS move and resize geometry, mouse targets, and desktop-anchored ink in the adjusted export");
    }

    private static void VerifyRectangleColors(BitmapSource screenshot)
    {
        var overlay = new SelectionWindow(screenshot);
        var ink = (InkCanvas)overlay.FindName("SelectionInk");
        var colorButton = (Button)overlay.FindName("ColorButton");
        var options = colorButton.ContextMenu.Items.OfType<MenuItem>().ToArray();
        Require(options.Length == 8 && options.Count(item => item.IsChecked) == 1, "The palette should start with one of eight colors selected.");
        var firstColor = ink.DefaultDrawingAttributes.Color;
        var firstMark = new Stroke(new StylusPointCollection([new StylusPoint(3, 5), new StylusPoint(8, 5)]),
            ink.DefaultDrawingAttributes);
        ink.Strokes.Add(firstMark);

        var blue = options.Single(item => (string)item.Header == "Blue");
        blue.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        var blueColor = Color.FromRgb(37, 99, 235);
        Require(ink.DefaultDrawingAttributes.Color == blueColor && blue.IsChecked &&
                options.Count(item => item.IsChecked) == 1 && firstMark.DrawingAttributes.Color == firstColor,
            "Changing the palette must apply to new marks while preserving existing colors.");

        var bounds = new Rect(new Point(48, 36), new Point(12, 10));
        var mark = RectangleInk.Create(bounds, ink.DefaultDrawingAttributes)
            ?? throw new InvalidOperationException("A valid rectangle should create one mark.");
        Require(mark.StylusPoints.Count == 5 && !mark.DrawingAttributes.FitToCurve &&
                mark.StylusPoints[0].ToPoint() == bounds.TopLeft && mark.StylusPoints[4].ToPoint() == bounds.TopLeft &&
                RectangleInk.Create(new Rect(0, 0, 0, 10), ink.DefaultDrawingAttributes) is null,
            "The rectangle must have four straight edges and ignore a click without a drag.");
        ink.Strokes.Add(mark);
        var export = SelectionImage.Create(screenshot, new Int32Rect(0, 0, 60, 44), new Size(60, 44), ink.Strokes);
        CheckBox(export, "clipboard bitmap");
        CheckBox(RoundTrip(export, new PngBitmapEncoder()), "PNG");
        CheckBox(RoundTrip(export, new JpegBitmapEncoder { QualityLevel = 94 }), "JPG");
        Console.WriteLine("PASS eight-color palette, existing colors, and open rectangles in clipboard/PNG/JPG");

        static void CheckBox(BitmapSource image, string format)
        {
            var pixels = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
            var sample = new byte[4];
            (int X, int Y)[] edges = [(30, 10), (48, 23), (30, 36), (12, 23)];
            foreach (var edge in edges)
            {
                pixels.CopyPixels(new Int32Rect(edge.X, edge.Y, 1, 1), sample, 4, 0);
                Require(sample[0] > 190 && sample[1] < 150 && sample[2] < 100, $"{format} lost a blue rectangle edge.");
            }
            pixels.CopyPixels(new Int32Rect(30, 23, 1, 1), sample, 4, 0);
            Require(sample[0] > 240 && sample[1] > 240 && sample[2] > 240, $"{format} filled the rectangle.");
        }
    }

    private static void RenderAbout(AboutWindow about, string path)
    {
        var content = (FrameworkElement)about.Content;
        var size = new Size(484, 421);
        content.Measure(size);
        content.Arrange(new Rect(size));
        content.UpdateLayout();

        var background = new DrawingVisual();
        using (var context = background.RenderOpen())
            context.DrawRectangle(about.Background, null, new Rect(size));
        var image = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, PixelFormats.Pbgra32);
        image.Render(background);
        image.Render(content);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var output = File.Create(path);
        encoder.Save(output);
    }

    private static BitmapSource RoundTrip(BitmapSource image, BitmapEncoder encoder)
    {
        using var buffer = new MemoryStream();
        encoder.Frames.Add(BitmapFrame.Create(image));
        encoder.Save(buffer);
        buffer.Position = 0;
        return BitmapFrame.Create(buffer, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
    }

    private static void CheckMarkedImage(BitmapSource image, string kind)
    {
        Require(image.PixelWidth == 40 && image.PixelHeight == 30, $"{kind} changed the selection's pixel size.");
        var pixels = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
        var sample = new byte[4];
        pixels.CopyPixels(new Int32Rect(1, 14, 1, 1), sample, 4, 0);
        Require(sample[2] > 205 && sample[1] < 115 && sample[0] < 125, $"{kind} lost the pen mark at the crop edge.");
        pixels.CopyPixels(new Int32Rect(20, 2, 1, 1), sample, 4, 0);
        Require(sample[2] > 240 && sample[1] > 240 && sample[0] > 240, $"{kind} altered pixels away from ink.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
