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

        // STARWARD_WEBMSG proves the WebView2 message API end to end: the page posts through
        // window.chrome.webview the way Edge pages do, and the host answers with PostWebMessageAsJson.
        var messageRoot = Environment.GetEnvironmentVariable("STARWARD_WEBMSG");
        if (!string.IsNullOrEmpty(messageRoot))
        {
            ContentHost.Visibility = Microsoft.UI.Xaml.Visibility.Visible;
            ErrorText.Visibility = Microsoft.UI.Xaml.Visibility.Collapsed;
            _ = AttachMessageProbeAsync(messageRoot);
            return;
        }

        // STARWARD_WEBRES_LOG proves WebResourceResponseReceived: every response the page's own
        // fetch/XHR calls receive is raised back to the host with its status and body.
        var responseUrl = Environment.GetEnvironmentVariable("STARWARD_WEBRES_LOG");
        if (!string.IsNullOrEmpty(responseUrl))
        {
            ContentHost.Visibility = Microsoft.UI.Xaml.Visibility.Visible;
            ErrorText.Visibility = Microsoft.UI.Xaml.Visibility.Collapsed;
            AddressText.Text = $"内容源：{responseUrl}（响应捕获探针）";
            _ = AttachResponseProbeAsync(responseUrl);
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
                Log.Info($"webres requested: {requestUri} [{e.ResourceContext}]");
                if (requestUri.EndsWith("/s.js", StringComparison.Ordinal))
                {
                    // Answering a real subresource proves the whole chain: WebKit asks, the provider raises,
                    // the factory builds a response, and the page renders what we handed over instead.
                    try
                    {
                        var script = "document.title='webres-ok';"
                            + "document.body.insertAdjacentHTML('afterbegin',"
                            + "'<p id=\"sw-marker\">WebResourceRequested 合成响应已生效</p>');";
                        var bytes = System.Text.Encoding.UTF8.GetBytes(script);
                        var stream = new Windows.Storage.Streams.InMemoryRandomAccessStream();
                        var dataWriter = new Windows.Storage.Streams.DataWriter(stream);
                        dataWriter.WriteBytes(bytes);
                        dataWriter.StoreAsync().AsTask().GetAwaiter().GetResult();
                        stream.Seek(0);
                        e.Response = core.Environment.CreateWebResourceResponse(
                            stream, 200, "OK",
                            "Content-Type: application/javascript\r\nX-Starward: intercepted");
                        Log.Info($"webres answered {requestUri}: status={e.Response?.StatusCode} size={e.Response?.Content?.Size}");
                    }
                    catch (Exception ex)
                    {
                        Log.Warn($"webres answer failed for {requestUri}: {ex.GetType().Name}: {ex.Message}");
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

    private async System.Threading.Tasks.Task AttachMessageProbeAsync(string root)
    {
        try
        {
            _host = LocalContentHost.Start(root);
            await ContentHost.EnsureCoreWebView2Async();
            var core = ContentHost.CoreWebView2;
            core.WebMessageReceived += (_, e) =>
            {
                var message = e.TryGetWebMessageAsString();
                Log.Info($"webmsg page->host: {message}");
                core.PostWebMessageAsJson($"{{\"kind\":\"resolve\",\"id\":7,\"json\":\"pong\"}}");
            };
            AddressText.Text = $"内容源：{_host.BaseAddress}（chrome.webview 消息探针）";
            core.Navigate(_host.BaseAddress.ToString());
        }
        catch (Exception ex)
        {
            Log.Error($"webmsg probe failed: {ex}");
            ErrorText.Visibility = Microsoft.UI.Xaml.Visibility.Visible;
            ErrorText.Text = $"消息探针失败：{ex.Message}";
        }
    }

    private void StopHost()
    {
        _host?.Dispose();
        _host = null;
    }

    private async System.Threading.Tasks.Task AttachResponseProbeAsync(string url)
    {
        try
        {
            await ContentHost.EnsureCoreWebView2Async();
            CoreWebView2 core = ContentHost.CoreWebView2;
            core.Settings.IsWebMessageEnabled = true;
            core.WebResourceResponseReceived += (sender, args) => _ = System.Threading.Tasks.Task.Run(async () =>
            {
                byte[] body = [];
                try
                {
                    using var content = await args.Response.GetContentAsync();
                    if (content is { Size: > 0 })
                    {
                        body = new byte[content.Size];
                        var reader = new Windows.Storage.Streams.DataReader(content);
                        await reader.LoadAsync((uint)content.Size);
                        reader.ReadBytes(body);
                    }
                }
                catch (Exception ex) when (ex is InvalidOperationException or NotSupportedException)
                {
                    Log.Warn($"webres body read failed: {ex.Message}");
                }
                Log.Info($"webres response {args.Response.StatusCode} {args.Request.Method} {args.Request.Uri} ({body.Length} bytes) {System.Text.Encoding.UTF8.GetString(body)}");
            });
            core.Navigate(url);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            Log.Warn($"webres probe failed: {ex.Message}");
        }
    }

}
