using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Navigation;

namespace AviationWeatherTool.Views;

public partial class AboutView : Window
{
    public AboutView()
    {
        InitializeComponent();

        var assembly = typeof(MainView).Assembly;
        var version = assembly.GetName().Version?.ToString(3) ?? "Unknown";
        VersionText.Text = $"Version {version}";
        RuntimeText.Text = $"Runtime: {RuntimeInformation.FrameworkDescription}";
    }

    private void EmailLink_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        e.Handled = true;
    }
}
