using System.Runtime.InteropServices;
using System.Windows;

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
}
