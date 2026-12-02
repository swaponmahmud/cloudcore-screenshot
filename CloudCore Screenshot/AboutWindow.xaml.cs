using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Navigation;

namespace CloudCoreScreenshot;

public partial class AboutWindow : Window
{
    public AboutWindow()
    {
        InitializeComponent();
        var assembly = typeof(AboutWindow).Assembly;
        VersionText.Text = $"Version {assembly.GetName().Version?.ToString(3)}";
        PublisherText.Text = $"Publisher: {assembly.GetCustomAttribute<AssemblyCompanyAttribute>()?.Company}";
        CopyrightText.Text = assembly.GetCustomAttribute<AssemblyCopyrightAttribute>()?.Copyright;
    }

    private void Website_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        e.Handled = true;
        try
        {
            Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Win32Exception ex)
        {
            System.Windows.MessageBox.Show(this, ex.Message, "Could not open website", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }
}
