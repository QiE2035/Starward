using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Starward.Linux;

namespace Starward.LinuxApp.Pages;

public sealed partial class LauncherPage : Page
{
    public LauncherPage()
    {
        InitializeComponent();
    }

    private void OnDetectClick(object sender, RoutedEventArgs e)
    {
        var paths = new LinuxPathService();
        StatusText.Text = $"数据目录：{paths.DataDirectory}\n前缀目录：{paths.PrefixesDirectory}";
    }

    private void OnWebViewProbeClick(object sender, RoutedEventArgs e)
    {
        Frame?.Navigate(typeof(WebViewProbePage));
    }

    private void OnMediaProbeClick(object sender, RoutedEventArgs e)
    {
        Frame?.Navigate(typeof(MediaProbePage));
    }
}
