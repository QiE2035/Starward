using System;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Starward.Linux.Web;

namespace Starward.LinuxApp.Pages;

/// <summary>
/// Probe for WebView2 on the Linux backend: loads its page from a loopback HTTP server, which is
/// the substitute for <c>WebResourceRequested</c> virtual-host interception.
/// </summary>
public sealed partial class WebViewProbePage : Page
{
    private LocalContentHost? _host;

    public WebViewProbePage()
    {
        InitializeComponent();
        Unloaded += (_, _) => StopHost();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);

        // A remote URL bypasses the loopback host: the gate proved local rendering, this proves the
        // network stack (TLS, redirects, script) that the real login and record pages need.
        var url = Environment.GetEnvironmentVariable("STARWARD_WEBVIEW_URL");
        if (!string.IsNullOrEmpty(url))
        {
            ContentHost.Visibility = Microsoft.UI.Xaml.Visibility.Visible;
            ErrorText.Visibility = Microsoft.UI.Xaml.Visibility.Collapsed;
            ContentHost.Source = new Uri(url);
            AddressText.Text = $"内容源：{url}（远程，验证网络与脚本）";
            return;
        }

        var root = Environment.GetEnvironmentVariable("STARWARD_WEBVIEW_ROOT") ?? "/tmp/wvprobe";
        try
        {
            _host = LocalContentHost.Start(root);
            ContentHost.Visibility = Microsoft.UI.Xaml.Visibility.Visible;
            ErrorText.Visibility = Microsoft.UI.Xaml.Visibility.Collapsed;
            ContentHost.Source = _host.BaseAddress;
            AddressText.Text = $"内容源：{_host.BaseAddress}（来自 {root}，回环 HTTP 供给）";
        }
        catch (Exception ex) when (ex is System.IO.IOException or System.IO.DirectoryNotFoundException or UnauthorizedAccessException)
        {
            ContentHost.Visibility = Microsoft.UI.Xaml.Visibility.Collapsed;
            ErrorText.Visibility = Microsoft.UI.Xaml.Visibility.Visible;
            ErrorText.Text = $"起不来回环内容服务：{ex.Message}";
        }
    }

    private void StopHost()
    {
        _host?.Dispose();
        _host = null;
    }
}
