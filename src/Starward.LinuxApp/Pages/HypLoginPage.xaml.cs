using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Starward.Linux.Passport;
using Starward.Linux.Web;

namespace Starward.LinuxApp.Pages;

/// <summary>
/// The HYP login page, moved off Windows' virtual-host interception.
/// </summary>
/// <remarks>
/// Windows loads <c>https://hyp-api.mihoyo.com/index.html</c> and answers that host from disk inside
/// <c>WebResourceRequested</c>. Here the same bundle is served by <see cref="LocalContentHost"/> and
/// loaded over loopback, which keeps the page's own origin working for its relative asset URLs. What
/// cannot survive the move is the origin itself: the page talks to <c>hyp-api.mihoyo.com</c> from
/// <c>127.0.0.1</c>, so anything cross-origin depends on miHoYo's CORS policy rather than on us.
/// The login result comes back as a navigation to <c>starward-hyp-login</c>, which is observed here
/// instead of being intercepted.
/// </remarks>
public sealed partial class HypLoginPage : Page
{
    private const string CallbackScheme = "starward-hyp-login";

    private LocalContentHost? _host;

    private string? _callback;

    public HypLoginPage()
    {
        InitializeComponent();
        Unloaded += (_, _) => StopHost();
    }

    /// <summary>Whatever the page handed back through the callback URL, for probes to read.</summary>
    public string? Callback => _callback;

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);

        var root = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "Web", "hyp_cn");
        try
        {
            _host = LocalContentHost.Start(root, upstream: "https://hyp-api.mihoyo.com");
            LoginView.NavigationStarting += (sender, args) => OnNavigationStarting(args.Uri);
            LoginView.Source = new Uri(_host.BaseAddress + "index.html" + BuildQuery());
            StatusText.Text = $"内容源：{_host.BaseAddress}（Assets/Web/hyp_cn，回环供给；其它路径反代到 hyp-api.mihoyo.com）";
        }
        catch (Exception ex) when (ex is System.IO.IOException or System.IO.DirectoryNotFoundException or UnauthorizedAccessException)
        {
            LoginView.Visibility = Microsoft.UI.Xaml.Visibility.Collapsed;
            ErrorText.Visibility = Microsoft.UI.Xaml.Visibility.Visible;
            ErrorText.Text = $"起不来本地登录页：{ex.Message}";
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
        foreach (var item in query)
        {
            sb.Append(item.Key).Append('=').Append(Uri.EscapeDataString(item.Value)).Append('&');
        }
        return sb.ToString();
    }

    private void StopHost()
    {
        // The handler is a throwaway lambda, so there is nothing to detach; the page owns the view
        // and both die together.
        _host?.Dispose();
        _host = null;
    }
}
