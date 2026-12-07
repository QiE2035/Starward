using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.Web.WebView2.Core;
using Windows.Storage.Streams;
using Starward.Linux.Passport;
using Windows.System;
using Log = Starward.Linux.Logger;

namespace Starward.LinuxApp.Pages;

/// <summary>
/// The HYP login page, loaded from its real origin and answered from disk on the way in.
/// </summary>
/// <remarks>
/// This mirrors the Windows window: it navigates to
/// <c>https://hyp-api.mihoyo.com/index.html</c> and answers requests for that host out of
/// <c>Assets/Web/hyp_cn</c> inside <c>WebResourceRequested</c>. Everything the page asks that has no
/// local file — the login API itself — is left alone and goes to the network, so the page keeps its
/// own origin and its relative asset URLs resolve without rewriting.
/// The login result comes back as a navigation to <c>starward-hyp-login</c>, which is observed here.
/// </remarks>
public sealed partial class HypLoginPage : Page
{
    private const string CallbackScheme = "starward-hyp-login";

    private const string ChinaHost = "https://hyp-api.mihoyo.com";

    private const string GlobalHost = "https://sg-hyp-api.hoyoverse.com";

    private const string Host = ChinaHost;

    private const string BundleFolder = "hyp_cn";

    private string? _callback;

    public HypLoginPage()
    {
        InitializeComponent();
    }

    /// <summary>Whatever the page handed back through the callback URL, for probes to read.</summary>
    public string? Callback => _callback;

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);

        LoginView.NavigationStarting += (sender, args) => OnNavigationStarting(args.Uri);
        _ = LoadLoginPageAsync();
    }

    private async Task LoadLoginPageAsync()
    {
        try
        {
            await LoginView.EnsureCoreWebView2Async();
            CoreWebView2 core = LoginView.CoreWebView2;
            core.Settings.IsWebMessageEnabled = true;
            core.WebMessageReceived += OnWebMessageReceived;
            bool live = Environment.GetEnvironmentVariable("STARWARD_HYP_LIVE") is { Length: > 0 };
            if (!live)
            {
                core.WebResourceRequested += OnWebResourceRequested;
                core.AddWebResourceRequestedFilter($"{Host}/*", CoreWebView2WebResourceContext.All);
            }

            if (Environment.GetEnvironmentVariable("STARWARD_WEBRES_CAPTURE") is { Length: > 0 })
            {
                // Off by default: wrapping the page's fetch/XHR is invasive, and the login flow gets
                // what it needs from the callback URL, so capture is only on when a probe asks.
                core.WebResourceResponseReceived += OnWebResourceResponseReceived;
            }
            // The bundle only knows how to talk through HYPClient/CefViewQuery, which exist on the
            // Windows host; the script installs them on top of chrome.webview before the page runs.
            await core.AddScriptToExecuteOnDocumentCreatedAsync(HypHostScript.Text);

            string url = $"{Host}/index.html{BuildQuery()}";
            core.Navigate(url);
            StatusText.Text = live
                ? $"内容源：{Host}（页面与资源全部走网络）"
                : $"内容源：{Host}（{BundleFolder} 由本地供给，其余请求直达网络）";
        }
        catch (Exception ex) when (ex is IOException or DirectoryNotFoundException or UnauthorizedAccessException or InvalidOperationException)
        {
            LoginView.Visibility = Microsoft.UI.Xaml.Visibility.Collapsed;
            ErrorText.Visibility = Microsoft.UI.Xaml.Visibility.Visible;
            ErrorText.Text = $"起不来登录页：{ex.Message}";
        }
    }

    /// <summary>
    /// Answers a request for the login host from the bundled folder when a matching file exists, and
    /// leaves every other request untouched so that it reaches the service.
    /// </summary>
    private void OnWebResourceRequested(CoreWebView2 sender, CoreWebView2WebResourceRequestedEventArgs args)
    {
        string requestUri = args.Request.Uri;
        if (!requestUri.StartsWith(Host, StringComparison.Ordinal))
        {
            return;
        }

        string path = new Uri(requestUri).LocalPath;
        if (path.EndsWith('/'))
        {
            path += "index.html";
        }

        string local = Path.GetFullPath(
            Path.Combine(AppContext.BaseDirectory, "Assets", "Web", BundleFolder, path.TrimStart('/')));
        string bundleRoot = Path.GetFullPath(
            Path.Combine(AppContext.BaseDirectory, "Assets", "Web", BundleFolder));
        if (!local.StartsWith(bundleRoot, StringComparison.Ordinal) || !File.Exists(local))
        {
            // The login API lives on the same host; only the page's own files are ours to answer.
            return;
        }

        string mime = Path.GetExtension(local) switch
        {
            ".html" => "text/html; charset=utf-8",
            ".css" => "text/css; charset=utf-8",
            ".js" => "application/javascript; charset=utf-8",
            ".json" => "application/json; charset=utf-8",
            ".svg" => "image/svg+xml",
            ".png" => "image/png",
            ".woff2" => "font/woff2",
            _ => "application/octet-stream",
        };

        Stream stream = File.OpenRead(local);
args.Response = sender.Environment.CreateWebResourceResponse(
            stream.AsRandomAccessStream(), 200, "OK", $"Content-Type: {mime}");
    }

    /// <summary>
    /// Answers the calls the bundle makes through <c>CefViewQuery</c>: it asks for the language, asks
    /// the host to open links, and reports when the user closes the dialog.
    /// </summary>
    /// <summary>
    /// Logs what came back from the network, and dumps the body when a probe names a URL fragment to
    /// watch. Reading the body is how the login ticket the page posts is observed at all.
    /// </summary>
    private void OnWebResourceResponseReceived(CoreWebView2 sender, CoreWebView2WebResourceResponseReceivedEventArgs args)
    {
        string uri = args.Request.Uri;
        string method = args.Request.Method;
        int status = args.Response.StatusCode;
        string? dumpFor = Environment.GetEnvironmentVariable("STARWARD_PROBE_DUMP_RESPONSE");

        _ = Task.Run(async () =>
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
            catch (Exception ex) when (ex is InvalidOperationException or NotSupportedException or ArgumentException)
            {
                Log.Warn($"webres couldn't read the body of {uri}: {ex.Message}");
            }

            Log.Info($"webres response {status} {method} {uri} ({body.Length} bytes)");
            if (!string.IsNullOrEmpty(dumpFor) && uri.Contains(dumpFor, StringComparison.Ordinal))
            {
                string path = Environment.GetEnvironmentVariable("STARWARD_PROBE_DUMP_FILE") ?? "/tmp/webres-body.txt";
                File.AppendAllText(path, $"\n=== {DateTime.Now:HH:mm:ss} {method} {uri} -> {status} ({body.Length} bytes) ===\n");
                File.AppendAllText(path, System.Text.Encoding.UTF8.GetString(body));
                Log.Info($"webres dumped {uri} to {path}");
            }
        });
    }

    private void OnWebMessageReceived(CoreWebView2 sender, CoreWebView2WebMessageReceivedEventArgs args)
    {
        string body = args.TryGetWebMessageAsString();
        JsonNode? message;
        try
        {
            message = JsonNode.Parse(body);
        }
        catch (System.Text.Json.JsonException)
        {
            Log.Warn($"hyp login sent something that is not JSON: {body}");
            return;
        }

        string? kind = message?["kind"]?.GetValue<string>();
        switch (kind)
        {
            case "query":
                HandleHostQuery(sender, message!);
                break;
            case "invoke":
                HandleHostInvoke(sender, message!);
                break;
            default:
                break; // emitted/listen/unlisten carry no meaning for this host
        }
    }

    private void HandleHostQuery(CoreWebView2 sender, JsonNode message)
    {
        string? id = message["id"]?.ToString();
        string? action = message["action"]?.GetValue<string>();
        string json = action switch
        {
            "getSettings" => $"{{\"language\":\"{CultureInfo.CurrentUICulture.Name}\"}}",
            _ => "{}",
        };
        sender.PostWebMessageAsJson($"{{\"kind\":\"resolve\",\"id\":{id},\"json\":{JsonValue.Create(json)}}}");
        Log.Info($"hyp login query {action} -> {json}");
    }

    private void HandleHostInvoke(CoreWebView2 sender, JsonNode message)
    {
        string? name = message["name"]?.GetValue<string>();
        if (name is "pageError" or "pageRejection")
        {
            JsonNode? args = message["args"];
            Log.Warn($"hyp login {name}: {args?["message"]} at {args?["source"]}:{args?["line"]}");
            if (args?["stack"] is { } stack)
            {
                Log.Warn($"hyp login stack: {stack}");
            }
            return;
        }

        HandleHostInvokeCore(sender, message);
    }

    private void HandleHostInvokeCore(CoreWebView2 sender, JsonNode message)
    {
        string? method = message["name"]?.GetValue<string>();
        JsonNode? argument = message["arg"];
        switch (method)
        {
            case "openInBrowser":
                string? url = argument?["url"]?.GetValue<string>()
                    ?? argument?["link"]?.GetValue<string>()
                    ?? argument?["href"]?.GetValue<string>();
                if (!string.IsNullOrEmpty(url))
                {
                    _ = Windows.System.Launcher.LaunchUriAsync(new Uri(url));
                    Log.Info($"hyp login opened {url} in the browser");
                }
                break;
            case "exitApp":
                StatusText.Text = "登录页已请求关闭窗口。";
                Log.Info("hyp login asked the host to close the window");
                break;
            default:
                Log.Info($"hyp login invoke {method} ignored");
                break;
        }
    }

    private void OnNavigationStarting(string? uri)
    {
        if (!HypLoginCallbackParser.IsCallback(uri))
        {
            // The page's own URL mentions the callback in a query parameter, so only the parser decides.
            return;
        }

        _callback = uri;
        HypLoginCallback? parsed = HypLoginCallbackParser.Parse(uri);
        if (parsed is null)
        {
            StatusText.Text = "登录页返回了回调，但没有 login_ticket：可能是取消了登录。";
            return;
        }

        // The exchange itself needs the ticket to be live, so the page only reports what came back;
        // the account layer turns it into a session where the user is looking at the account list.
        StatusText.Text = parsed.HasToken
            ? $"登录成功：已拿到 ticket（{parsed.LoginTicket.Length} 字符）与 token（{parsed.TokenType}）。"
            : $"已拿到登录 ticket（{parsed.LoginTicket.Length} 字符），等待换取 token。";
    }


    /// <summary>Feeds the page a callback URL, for headless captures.</summary>
    public void ProbeCallback(string uri)
    {
        OnNavigationStarting(uri);
    }

    /// <summary>
    /// The query the Windows window sends. Values that describe a Windows machine (build number,
    /// device model) are kept as literal strings rather than guessed, because the page only needs
    /// them to be present and consistent; a wrong guess would be harder to notice than a placeholder.
    /// </summary>
    private static string BuildQuery()
    {
        var query = new List<KeyValuePair<string, string>>
        {
            new("channel", "1"),
            new("subChannel", "1"),
            new("clientEnv", "production"),
            new("cps", "hyp_mihoyo"),
            new("launcherId", "jGHBHlcOq1"),
            new("primaryGame", "hyp_cn"),
            new("version", "1.20.1.392"),
            new("language", "zh-cn"),
            new("schema", CallbackScheme),
            new("deviceId", "starward-linux"),
            new("deviceFp", "starward-linux"),
            new("deviceName", Environment.MachineName),
            new("deviceModel", "x86_64"),
            new("osSystem", $"Linux {Environment.OSVersion.Version}"),
            new("useLogin", "true"),
            new("forceLogin", "true"),
            new("useMultiAccount", "false"),
            new("enableBetaLogin", "false"),
            new("enablePay", "false"),
            new("standalone", "false"),
            new("clientPreview", "false"),
            new("uploadLog", "false"),
            new("showUpdateToast", "false"),
            new("isGoogleNative", "false"),
            new("hasGoogleParams", "false"),
            new("cpuInfo", ""),
            new("uapc", ""),
            new("loginThirdparty", "tp"),
        };

        var sb = new StringBuilder("?");
        foreach (KeyValuePair<string, string> item in query)
        {
            sb.Append(item.Key).Append('=').Append(Uri.EscapeDataString(item.Value)).Append('&');
        }
        return sb.ToString();
    }
}
