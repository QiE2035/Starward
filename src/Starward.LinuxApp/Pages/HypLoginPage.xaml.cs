using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.Web.WebView2.Core;
using Starward.Linux.Passport;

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
            core.WebResourceRequested += OnWebResourceRequested;
            core.AddWebResourceRequestedFilter($"{Host}/*", CoreWebView2WebResourceContext.All);

            string url = $"{Host}/index.html{BuildQuery()}";
            core.Navigate(url);
            StatusText.Text = $"内容源：{Host}（{BundleFolder} 由本地供给，其余请求直达网络）";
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
