using System;
using Log = Starward.Linux.Logger;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;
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

        // STARWARD_WEBRES proves the provider answers WebResourceRequested: the filter makes the
        // loopback endpoint serve the document, and every request it pulls in is logged.
        var webResUrl = Environment.GetEnvironmentVariable("STARWARD_WEBRES");
        if (!string.IsNullOrEmpty(webResUrl))
        {
            ContentHost.Visibility = Microsoft.UI.Xaml.Visibility.Visible;
            ErrorText.Visibility = Microsoft.UI.Xaml.Visibility.Collapsed;
            AddressText.Text = $"内容源：{webResUrl}（WebResourceRequested 探针）";
            _ = AttachInterceptionAsync(webResUrl);
            return;
        }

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

    private async System.Threading.Tasks.Task AttachInterceptionAsync(string url)
    {
        try
        {
            await ContentHost.EnsureCoreWebView2Async();
            var core = ContentHost.CoreWebView2;
            core.WebResourceRequested += (_, e) =>
            {
                var requestUri = e.Request.Uri;
                Log.Info($"webres requested: {requestUri} [{e.ResourceContext}] ends-with={requestUri.EndsWith("/s.js", StringComparison.Ordinal)}");
                if (requestUri.EndsWith("/s.js", StringComparison.Ordinal))
                {
                    try
                    {
                        Log.Info("webres branch entered");
                        var script = "document.title='webres-ok';"
                            + "document.body.insertAdjacentHTML('afterbegin',"
                            + "'<p id=\"sw-marker\">WebResourceRequested 合成响应已生效</p>');";
                        var bytes = System.Text.Encoding.UTF8.GetBytes(script);
                        var stream = new Windows.Storage.Streams.InMemoryRandomAccessStream();
                        var dataWriter = new Windows.Storage.Streams.DataWriter(stream);
                        dataWriter.WriteBytes(bytes);
                        var stored = dataWriter.StoreAsync().AsTask().GetAwaiter().GetResult();
                        stream.Seek(0);
                        Log.Info($"webres stream ready bytes={bytes.Length} stored={stored} size={stream.Size}");
                        var response = core.Environment.CreateWebResourceResponse(
                            stream, 200, "OK",
                            "Content-Type: application/javascript\r\nX-Starward: intercepted");
                        Log.Info($"webres response created: {response is null}");
                        e.Response = response;
                        Log.Info($"webres assigned, readback={e.Response?.StatusCode} size={e.Response?.Content?.Size}");
                    }
                    catch (Exception ex)
                    {
                        Log.Warn($"webres branch threw: {ex.GetType().Name}: {ex.Message}");
                    }
                }
            };
            core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
            Log.Info($"webres filter installed, navigating to {url}");
            ContentHost.Source = new Uri(url);
        }
        catch (Exception ex)
        {
            Log.Error($"webres probe failed: {ex}");
            ErrorText.Visibility = Microsoft.UI.Xaml.Visibility.Visible;
            ErrorText.Text = $"WebResourceRequested 探针失败：{ex.Message}";
        }
    }

    private void StopHost()
    {
        _host?.Dispose();
        _host = null;
    }
}
