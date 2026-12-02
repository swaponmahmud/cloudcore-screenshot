using System.Diagnostics;
using System.Drawing;
using Forms = System.Windows.Forms;

namespace CloudCoreScreenshot;

internal sealed class TrayIconService : IDisposable
{
    private readonly Forms.NotifyIcon _notifyIcon;
    private readonly Icon _icon;
    private readonly Action _capture;
    private bool _disposed;

    public TrayIconService(Action capture, Action about, Action exit)
    {
        _capture = capture;
        _icon = LoadIcon();
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Take screenshot", null, (_, _) => capture());
        menu.Items.Add("Open Desktop", null, (_, _) => OpenDesktop());
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("About CloudCore Screenshot", null, (_, _) => about());
        menu.Items.Add("Exit", null, (_, _) => exit());

        _notifyIcon = new Forms.NotifyIcon
        {
            Text = "CloudCore Screenshot — Print Screen to capture",
            Icon = _icon,
            ContextMenuStrip = menu,
            Visible = true
        };
        _notifyIcon.DoubleClick += (_, _) => _capture();
    }

    public void ShowWelcome()
    {
        _notifyIcon.BalloonTipTitle = "CloudCore Screenshot is ready";
        _notifyIcon.BalloonTipText = "Press Print Screen, then drag to select an area.";
        _notifyIcon.BalloonTipIcon = Forms.ToolTipIcon.Info;
        _notifyIcon.ShowBalloonTip(3500);
    }

    public void ShowResult(CaptureResult result)
    {
        _notifyIcon.BalloonTipTitle = "CloudCore Screenshot";
        _notifyIcon.BalloonTipText = result.Message;
        _notifyIcon.BalloonTipIcon = Forms.ToolTipIcon.Info;
        _notifyIcon.ShowBalloonTip(2600);
    }

    private static void OpenDesktop()
    {
        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{desktop}\"") { UseShellExecute = true });
    }

    private static Icon LoadIcon()
    {
        using var stream = typeof(TrayIconService).Assembly.GetManifestResourceStream("CloudCoreScreenshot.AppIcon")
            ?? throw new InvalidOperationException("The application icon resource is missing.");
        using var icon = new Icon(stream, Forms.SystemInformation.SmallIconSize);
        return (Icon)icon.Clone();
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _icon.Dispose();
    }

}
