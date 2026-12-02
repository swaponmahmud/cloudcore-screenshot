using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace CloudCoreScreenshot;

public partial class App : System.Windows.Application
{
    private Mutex? _singleInstance;
    private KeyboardHook? _keyboardHook;
    private TrayIconService? _tray;
    private bool _captureRunning;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstance = new Mutex(true, @"Local\CloudCoreSoft.CloudCoreScreenshot", out var createdNew);
        if (!createdNew)
        {
            Shutdown();
            return;
        }

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        _tray = new TrayIconService(BeginCapture, ShowAbout, ExitApplication);
        _keyboardHook = new KeyboardHook();
        _keyboardHook.PrintScreenPressed += (_, _) => Dispatcher.BeginInvoke(BeginCapture);
        _tray.ShowWelcome();
    }

    private async void BeginCapture()
    {
        if (_captureRunning)
            return;

        _captureRunning = true;
        try
        {
            var result = await CaptureService.CaptureAsync();
            if (result is not null)
                _tray?.ShowResult(result);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(ex.Message, "CloudCore Screenshot", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _captureRunning = false;
        }
    }

    private static void ShowAbout()
    {
        var about = new AboutWindow();
        about.ShowDialog();
    }

    private void ExitApplication()
    {
        _keyboardHook?.Dispose();
        _keyboardHook = null;
        _tray?.Dispose();
        _tray = null;
        Shutdown();
    }

    private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        System.Windows.MessageBox.Show(e.Exception.Message, "CloudCore Screenshot", MessageBoxButton.OK, MessageBoxImage.Error);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _keyboardHook?.Dispose();
        _tray?.Dispose();
        _singleInstance?.Dispose();
        base.OnExit(e);
    }
}
