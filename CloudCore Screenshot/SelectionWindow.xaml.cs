using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Rect = System.Windows.Rect;
using Point = System.Windows.Point;
using Control = System.Windows.Controls.Control;
using Button = System.Windows.Controls.Button;
using MenuItem = System.Windows.Controls.MenuItem;
using Ellipse = System.Windows.Shapes.Ellipse;
using Forms = System.Windows.Forms;

namespace CloudCoreScreenshot;

public partial class SelectionWindow : Window
{
    private readonly BitmapSource _screenshot;
    private Point _start;
    private Rect _selection = Rect.Empty;
    private bool _dragging;
    private (SelectionGrip Grip, Rect Bounds, Point Pointer)? _selectionEdit;
    private AnnotationTool _annotationTool;
    private Point? _rectangleStart;

    internal CaptureResult? Result { get; private set; }

    internal SelectionWindow(BitmapSource screenshot)
    {
        InitializeComponent();
        _screenshot = screenshot;
        ScreenshotImage.Source = screenshot;

        Left = SystemParameters.VirtualScreenLeft;
        Top = SystemParameters.VirtualScreenTop;
        Width = SystemParameters.VirtualScreenWidth;
        Height = SystemParameters.VirtualScreenHeight;
        Loaded += (_, _) =>
        {
            InitialShade.Width = OverlayCanvas.ActualWidth;
            InitialShade.Height = OverlayCanvas.ActualHeight;
            Activate();
            Focus();
        };
    }

    private void Overlay_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _start = Clamp(e.GetPosition(OverlayCanvas));
        _selection = Rect.Empty;
        _dragging = true;
        SetAnnotationTool(AnnotationTool.None);
        SelectionInk.Strokes.Clear();
        SelectionInk.Visibility = Visibility.Collapsed;
        SelectionGrips.Visibility = Visibility.Collapsed;
        OverlayCanvas.CaptureMouse();
        HintPanel.Visibility = Visibility.Collapsed;
        ActionPanel.Visibility = Visibility.Collapsed;
        SizeBadge.Visibility = Visibility.Collapsed;
        SelectionBorder.Visibility = Visibility.Visible;
        InitialShade.Visibility = Visibility.Collapsed;
        SetShadeVisibility(Visibility.Visible);
        UpdateSelection(_start);
        e.Handled = true;
    }

    private void Overlay_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_dragging)
            return;

        UpdateSelection(Clamp(e.GetPosition(OverlayCanvas)));
    }

    private void Overlay_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_dragging)
            return;

        UpdateSelection(Clamp(e.GetPosition(OverlayCanvas)));
        _dragging = false;
        OverlayCanvas.ReleaseMouseCapture();
        if (_selection.Width < SelectionGeometry.MinimumSize || _selection.Height < SelectionGeometry.MinimumSize)
        {
            ResetSelection();
            return;
        }

        SelectionInk.Visibility = Visibility.Visible;
        SelectionGrips.Visibility = Visibility.Visible;
        UpdateSelectionGrips();
        ActionPanel.Visibility = Visibility.Visible;
        PositionActionPanel();
        e.Handled = true;
    }

    private void UpdateSelection(Point current)
    {
        var left = Math.Min(_start.X, current.X);
        var top = Math.Min(_start.Y, current.Y);
        var right = Math.Max(_start.X, current.X);
        var bottom = Math.Max(_start.Y, current.Y);
        SetSelection(new Rect(left, top, right - left, bottom - top));
    }

    internal void SetSelection(Rect bounds)
    {
        if (bounds == _selection)
            return;

        // Keep ink anchored to the captured desktop as the crop origin changes.
        if (SelectionInk.Strokes.Count > 0 && bounds.TopLeft != _selection.TopLeft)
            SelectionInk.Strokes.Transform(new Matrix(1, 0, 0, 1, _selection.Left - bounds.Left, _selection.Top - bounds.Top), false);

        _selection = bounds;
        Place(SelectionBorder, bounds.Left, bounds.Top, bounds.Width, bounds.Height);
        Place(SelectionInk, bounds.Left, bounds.Top, bounds.Width, bounds.Height);
        UpdateShades();

        var pixelRect = GetPixelSelection();
        SizeText.Text = $"{pixelRect.Width} × {pixelRect.Height}";
        Canvas.SetLeft(SizeBadge, Math.Min(bounds.Left + 5, Math.Max(0, OverlayCanvas.ActualWidth - 90)));
        Canvas.SetTop(SizeBadge, bounds.Top > 30 ? bounds.Top - 27 : bounds.Top + 5);
        SizeBadge.Visibility = Visibility.Visible;
        if (SelectionGrips.Visibility == Visibility.Visible)
            UpdateSelectionGrips();
    }

    private void UpdateSelectionGrips()
    {
        var bounds = _selection;
        var gripWidth = Math.Min(12, bounds.Width / 3);
        var gripHeight = Math.Min(12, bounds.Height / 3);
        var innerWidth = bounds.Width - 2 * gripWidth;
        var innerHeight = bounds.Height - 2 * gripHeight;

        Place(MoveGrip, bounds.Left, bounds.Top, bounds.Width, bounds.Height);
        Place(LeftGrip, bounds.Left, bounds.Top + gripHeight, Math.Min(6, gripWidth), innerHeight);
        Place(RightGrip, bounds.Right - Math.Min(6, gripWidth), bounds.Top + gripHeight, Math.Min(6, gripWidth), innerHeight);
        Place(TopGrip, bounds.Left + gripWidth, bounds.Top, innerWidth, Math.Min(6, gripHeight));
        Place(BottomGrip, bounds.Left + gripWidth, bounds.Bottom - Math.Min(6, gripHeight), innerWidth, Math.Min(6, gripHeight));
        Place(TopLeftGrip, bounds.Left, bounds.Top, gripWidth, gripHeight);
        Place(TopRightGrip, bounds.Right - gripWidth, bounds.Top, gripWidth, gripHeight);
        Place(BottomLeftGrip, bounds.Left, bounds.Bottom - gripHeight, gripWidth, gripHeight);
        Place(BottomRightGrip, bounds.Right - gripWidth, bounds.Bottom - gripHeight, gripWidth, gripHeight);
    }

    private void Grip_DragStarted(object sender, DragStartedEventArgs e)
    {
        var grip = Enum.Parse<SelectionGrip>((string)((Thumb)e.Source).Tag);
        _selectionEdit = (grip, _selection, Mouse.GetPosition(OverlayCanvas));
        ActionPanel.Visibility = Visibility.Collapsed;
        e.Handled = true;
    }

    private void Grip_DragDelta(object sender, DragDeltaEventArgs e)
    {
        if (_selectionEdit is not { } edit)
            return;

        var delta = Mouse.GetPosition(OverlayCanvas) - edit.Pointer;
        var viewport = new Rect(0, 0, OverlayCanvas.ActualWidth, OverlayCanvas.ActualHeight);
        SetSelection(SelectionGeometry.Drag(edit.Bounds, edit.Grip, delta, viewport));
        e.Handled = true;
    }

    private void Grip_DragCompleted(object sender, DragCompletedEventArgs e)
    {
        if (_selectionEdit is not { } edit)
            return;

        _selectionEdit = null;
        if (e.Canceled)
            SetSelection(edit.Bounds);

        UpdateSelectionGrips();
        ActionPanel.Visibility = Visibility.Visible;
        PositionActionPanel();
        e.Handled = true;
    }

    private void UpdateShades()
    {
        var width = OverlayCanvas.ActualWidth;
        var height = OverlayCanvas.ActualHeight;
        Place(TopShade, 0, 0, width, _selection.Top);
        Place(BottomShade, 0, _selection.Bottom, width, Math.Max(0, height - _selection.Bottom));
        Place(LeftShade, 0, _selection.Top, _selection.Left, _selection.Height);
        Place(RightShade, _selection.Right, _selection.Top, Math.Max(0, width - _selection.Right), _selection.Height);
    }

    private void PositionActionPanel()
    {
        ActionPanel.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
        var monitor = Forms.Screen.FromPoint(Forms.Cursor.Position).Bounds;
        var viewport = new Rect(
            OverlayCanvas.PointFromScreen(new Point(monitor.Left, monitor.Top)),
            OverlayCanvas.PointFromScreen(new Point(monitor.Right, monitor.Bottom)));
        viewport.Intersect(new Rect(0, 0, OverlayCanvas.ActualWidth, OverlayCanvas.ActualHeight));
        if (viewport.IsEmpty || viewport.Width == 0 || viewport.Height == 0)
            viewport = new Rect(0, 0, OverlayCanvas.ActualWidth, OverlayCanvas.ActualHeight);

        var position = GetActionPanelPosition(_selection, viewport, ActionPanel.DesiredSize);
        Canvas.SetLeft(ActionPanel, position.X);
        Canvas.SetTop(ActionPanel, position.Y);
    }

    internal static Point GetActionPanelPosition(Rect selection, Rect viewport, System.Windows.Size panelSize)
    {
        const double margin = 8;
        const double gap = 9;
        var minX = viewport.Left + margin;
        var maxX = Math.Max(minX, viewport.Right - panelSize.Width - margin);
        var minY = viewport.Top + margin;
        var maxY = Math.Max(minY, viewport.Bottom - panelSize.Height - margin);
        var x = Math.Clamp(selection.Right - panelSize.Width, minX, maxX);

        // A selection that fills the screen leaves no space outside it.
        var below = selection.Bottom + gap;
        var above = selection.Top - panelSize.Height - gap;
        var y = below <= maxY ? below : above >= minY ? above : selection.Bottom - panelSize.Height - gap;
        return new Point(x, Math.Clamp(y, minY, maxY));
    }

    private void Pen_Click(object sender, RoutedEventArgs e) => ToggleAnnotationTool(AnnotationTool.Pen);
    private void Rectangle_Click(object sender, RoutedEventArgs e) => ToggleAnnotationTool(AnnotationTool.Rectangle);
    private void Copy_Click(object sender, RoutedEventArgs e) => CopySelection();
    private void SaveAs_Click(object sender, RoutedEventArgs e) => SaveSelectionAs();
    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();

    private void OpenColors_Click(object sender, RoutedEventArgs e)
    {
        ColorButton.ContextMenu.PlacementTarget = ColorButton;
        ColorButton.ContextMenu.IsOpen = true;
    }

    private void AnnotationColor_Click(object sender, RoutedEventArgs e)
    {
        if (e.Source is not MenuItem { Icon: Ellipse { Fill: SolidColorBrush swatch } } selected)
            return;

        var attributes = SelectionInk.DefaultDrawingAttributes.Clone();
        attributes.Color = swatch.Color;
        SelectionInk.DefaultDrawingAttributes = attributes;
        CurrentColorSwatch.Fill = swatch;

        foreach (MenuItem item in ColorButton.ContextMenu.Items)
            item.IsChecked = ReferenceEquals(item, selected);

        var label = $"Annotation color: {selected.Header}";
        ColorButton.ToolTip = label;
        AutomationProperties.SetName(ColorButton, label);
        if (_annotationTool != AnnotationTool.None)
            SelectionInk.Focus();
    }

    private void ToggleAnnotationTool(AnnotationTool tool) =>
        SetAnnotationTool(_annotationTool == tool ? AnnotationTool.None : tool);

    private void SetAnnotationTool(AnnotationTool tool)
    {
        if (_rectangleStart.HasValue)
            SelectionInk.ReleaseMouseCapture();

        _annotationTool = tool;
        var active = tool != AnnotationTool.None;
        SelectionInk.EditingMode = tool == AnnotationTool.Pen ? InkCanvasEditingMode.Ink : InkCanvasEditingMode.None;
        SelectionInk.Cursor = tool == AnnotationTool.Rectangle ? System.Windows.Input.Cursors.Cross : System.Windows.Input.Cursors.Pen;
        SelectionInk.IsHitTestVisible = active;
        MoveGrip.IsHitTestVisible = !active;
        SetToolButtonState(PenButton, "pen", tool == AnnotationTool.Pen);
        SetToolButtonState(RectangleButton, "rectangle", tool == AnnotationTool.Rectangle);
        if (active)
            SelectionInk.Focus();
    }

    private static void SetToolButtonState(Button button, string tool, bool enabled)
    {
        AutomationProperties.SetName(button, $"Turn {(enabled ? "off" : "on")} {tool}");
        if (enabled)
            button.SetResourceReference(Control.BorderBrushProperty, "AccentBrush");
        else
            button.ClearValue(Control.BorderBrushProperty);
    }

    private void Ink_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_annotationTool != AnnotationTool.Rectangle || !SelectionInk.CaptureMouse())
            return;

        _rectangleStart = GetInkPoint(e);
        RectanglePreview.Stroke = new SolidColorBrush(SelectionInk.DefaultDrawingAttributes.Color);
        RectanglePreview.StrokeThickness = SelectionInk.DefaultDrawingAttributes.Width;
        e.Handled = true;
    }

    private void Ink_PreviewMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (_rectangleStart is not Point start)
            return;

        RectanglePreview.Points = new PointCollection(RectangleInk.Outline(new Rect(start, GetInkPoint(e))));
        RectanglePreview.Visibility = Visibility.Visible;
        e.Handled = true;
    }

    private void Ink_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_rectangleStart is not Point start)
            return;

        var bounds = new Rect(start, GetInkPoint(e));
        SelectionInk.ReleaseMouseCapture();
        if (RectangleInk.Create(bounds, SelectionInk.DefaultDrawingAttributes) is { } stroke)
            SelectionInk.Strokes.Add(stroke);
        e.Handled = true;
    }

    private void Ink_LostMouseCapture(object sender, System.Windows.Input.MouseEventArgs e)
    {
        _rectangleStart = null;
        RectanglePreview.Visibility = Visibility.Collapsed;
    }

    private Point GetInkPoint(System.Windows.Input.MouseEventArgs e)
    {
        var point = e.GetPosition(SelectionInk);
        return new Point(Math.Clamp(point.X, 0, SelectionInk.ActualWidth), Math.Clamp(point.Y, 0, SelectionInk.ActualHeight));
    }

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && ActionPanel.IsVisible && Keyboard.FocusedElement is not System.Windows.Controls.Button)
        {
            e.Handled = true;
            CopySelection();
        }
        else if (e.Key == Key.S && ActionPanel.IsVisible && Keyboard.Modifiers is ModifierKeys.None or ModifierKeys.Control)
        {
            e.Handled = true;
            if (!e.IsRepeat)
                SaveSelectionAs();
        }
        else if (e.Key is Key.P or Key.B && ActionPanel.IsVisible && Keyboard.Modifiers == ModifierKeys.None)
        {
            if (!e.IsRepeat)
                ToggleAnnotationTool(e.Key == Key.P ? AnnotationTool.Pen : AnnotationTool.Rectangle);
            e.Handled = true;
        }
        else if (e.Key == Key.Z && ActionPanel.IsVisible && Keyboard.Modifiers == ModifierKeys.Control &&
                 SelectionInk.Strokes.Count > 0)
        {
            SelectionInk.Strokes.RemoveAt(SelectionInk.Strokes.Count - 1);
            e.Handled = true;
        }
    }

    private void CopySelection()
    {
        var pixels = GetPixelSelection();
        if (pixels.IsEmpty)
            return;

        SetClipboardImage(SelectionImage.Create(_screenshot, pixels, _selection.Size, SelectionInk.Strokes));
        Result = new CaptureResult($"Copied {pixels.Width} × {pixels.Height} screenshot to clipboard");
        DialogResult = true;
    }

    private void SaveSelectionAs()
    {
        var pixels = GetPixelSelection();
        if (pixels.IsEmpty || ScreenshotSave.ChooseDestination(this) is not { } destination)
            return;

        try
        {
            var image = SelectionImage.Create(_screenshot, pixels, _selection.Size, SelectionInk.Strokes);
            destination.Encoder.Frames.Add(BitmapFrame.Create(image));
            using var stream = File.Create(destination.Path);
            destination.Encoder.Save(stream);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            System.Windows.MessageBox.Show(this, $"Could not save the screenshot. {ex.Message}",
                "Save As", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        Result = new CaptureResult($"Saved screenshot as {Path.GetFileName(destination.Path)}", destination.Path);
        DialogResult = true;
    }

    private Int32Rect GetPixelSelection()
    {
        if (_selection.IsEmpty || OverlayCanvas.ActualWidth <= 0 || OverlayCanvas.ActualHeight <= 0)
            return Int32Rect.Empty;

        var scaleX = _screenshot.PixelWidth / OverlayCanvas.ActualWidth;
        var scaleY = _screenshot.PixelHeight / OverlayCanvas.ActualHeight;
        var x = Math.Clamp((int)Math.Round(_selection.Left * scaleX), 0, _screenshot.PixelWidth - 1);
        var y = Math.Clamp((int)Math.Round(_selection.Top * scaleY), 0, _screenshot.PixelHeight - 1);
        var right = Math.Clamp((int)Math.Round(_selection.Right * scaleX), x + 1, _screenshot.PixelWidth);
        var bottom = Math.Clamp((int)Math.Round(_selection.Bottom * scaleY), y + 1, _screenshot.PixelHeight);
        return new Int32Rect(x, y, right - x, bottom - y);
    }

    private static void SetClipboardImage(BitmapSource image)
    {
        Exception? lastError = null;
        for (var attempt = 0; attempt < 4; attempt++)
        {
            try
            {
                System.Windows.Clipboard.SetImage(image);
                return;
            }
            catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or ExternalException)
            {
                lastError = ex;
                Thread.Sleep(55);
            }
        }

        throw new InvalidOperationException("The clipboard is busy. Please try again.", lastError);
    }

    private Point Clamp(Point point) => new(
        Math.Clamp(point.X, 0, OverlayCanvas.ActualWidth),
        Math.Clamp(point.Y, 0, OverlayCanvas.ActualHeight));

    private void ResetSelection()
    {
        _selection = Rect.Empty;
        HintPanel.Visibility = Visibility.Visible;
        SelectionBorder.Visibility = Visibility.Collapsed;
        SelectionGrips.Visibility = Visibility.Collapsed;
        ActionPanel.Visibility = Visibility.Collapsed;
        SizeBadge.Visibility = Visibility.Collapsed;
        SetShadeVisibility(Visibility.Collapsed);
        InitialShade.Visibility = Visibility.Visible;
    }

    private void SetShadeVisibility(Visibility visibility)
    {
        TopShade.Visibility = visibility;
        BottomShade.Visibility = visibility;
        LeftShade.Visibility = visibility;
        RightShade.Visibility = visibility;
    }

    private static void Place(FrameworkElement element, double x, double y, double width, double height)
    {
        Canvas.SetLeft(element, x);
        Canvas.SetTop(element, y);
        element.Width = Math.Max(0, width);
        element.Height = Math.Max(0, height);
    }

    private enum AnnotationTool
    {
        None,
        Pen,
        Rectangle
    }
}
