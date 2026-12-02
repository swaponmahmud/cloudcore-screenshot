using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using SaveFileDialog = Microsoft.Win32.SaveFileDialog;

namespace CloudCoreScreenshot;

internal static class ScreenshotSave
{
    internal static (string Path, BitmapEncoder Encoder)? ChooseDestination(Window owner)
    {
        var dialog = CreateDialog();
        BitmapEncoder? encoder = null;
        dialog.FileOk += (_, args) =>
        {
            encoder = CreateEncoder(dialog.FileName, dialog.FilterIndex);
            if (encoder is not null)
                return;

            args.Cancel = true;
            System.Windows.MessageBox.Show(owner, "Use .png for PNG or .jpg or .jpeg for JPEG.",
                "Save As", MessageBoxButton.OK, MessageBoxImage.Information);
        };

        return dialog.ShowDialog(owner) == true && encoder is not null ? (dialog.FileName, encoder) : null;
    }

    internal static SaveFileDialog CreateDialog() => new()
    {
        Title = "Save As",
        InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
        FileName = $"Screenshot_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}",
        Filter = "PNG image (*.png)|*.png|JPEG image (*.jpg;*.jpeg)|*.jpg;*.jpeg",
        FilterIndex = 1,
        AddExtension = true,
        OverwritePrompt = true
    };

    internal static BitmapEncoder? CreateEncoder(string path, int filterIndex) =>
        (filterIndex, Path.GetExtension(path).ToLowerInvariant()) switch
        {
            (1, ".png") => new PngBitmapEncoder(),
            (2, ".jpg" or ".jpeg") => new JpegBitmapEncoder { QualityLevel = 94 },
            _ => null
        };
}
