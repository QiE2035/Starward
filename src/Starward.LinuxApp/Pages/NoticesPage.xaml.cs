using System;
using System.Globalization;
using System.Linq;
using Microsoft.UI.Xaml;
using Starward.Core;
using Starward.Core.GameNotice;
using Starward.Linux.Accounts;
using Starward.Linux.Web;

namespace Starward.LinuxApp.Pages;

/// <summary>
/// Reads a game's announcements.
/// </summary>
/// <remarks>
/// <para>
/// There is no announcement API in <c>Starward.Core</c>: upstream opens the SDK page in a WebView and lets the
/// page fetch its own list, and this page does the same. The difference is the origin — the SDK page builds
/// absolute URLs from <c>window.location</c> and expects to run on <c>sdk.mihoyo.com</c>. The loopback host
/// serves the page from 127.0.0.1 and proxies everything else upstream (rewriting the origin in the HTML),
/// so the page behaves as it does inside the game without a WebResourceRequested hook.
/// </para>
/// <para>
/// The account is optional: announcements are public, and the SDK page falls back to a default uid when the
/// query carries 0. Signing in only adds the "your own region" nicety.
/// </para>
/// </remarks>
public sealed partial class NoticesPage : PageBase
{
    private LocalContentHost? _host;


    public NoticesPage()
    {
        InitializeComponent();
        Loaded += (_, _) => Load();
        Unloaded += (_, _) => StopHost();
    }


    /// <summary>Re-runs the load for a given game, for headless captures.</summary>
    public void ProbeLoad(GameBiz gameBiz)
    {
        _gameBiz = gameBiz;
        Load();
    }


    private GameBiz _gameBiz = new(GameBiz.hk4e_cn);


    private void Load()
    {
        GameBiz gameBiz = HasGame ? CurrentGameBiz : _gameBiz;
        if (gameBiz.Value is not ("hk4e_cn" or "hk4e_bilibili" or "hk4e_global" or "hkrpg_cn" or "hkrpg_bilibili" or "hkrpg_global" or "nap_cn" or "nap_bilibili" or "nap_global" or "bh3_cn" or "bh3_global"))
        {
            StatusText.Text = $"{gameBiz.Value} 没有公告页。";
            return;
        }

        // The SDK page carries the uid in its query; with 0 it asks for announcements of nobody and the list
        // comes back empty. Use the saved account when there is one, which is what the Windows window does.
        long uid = 0;
        try
        {
            var accounts = new GameAccountService(new GameAccountRepository());
            if (accounts.GetAccounts(gameBiz, null).FirstOrDefault() is { Uid: > 0 } snapshot)
            {
                uid = snapshot.Uid;
            }
        }
        catch (Exception ex)
        {
            StatusText.Text = $"读账号失败（不影响公告页）：{ex.Message}";
        }

        string page = GameNoticeClient.GetGameNoticeUrl(gameBiz, uid, CultureInfo.CurrentUICulture.Name);
        int scheme = page.IndexOf("://", StringComparison.Ordinal);
        int slash = page.IndexOf('/', scheme + 3);
        string upstream = page[..slash];
        string relative = page[(slash + 1)..];

        try
        {
            StopHost();
            _host = LocalContentHost.StartProxy(upstream);
            NoticeView.Source = new Uri(_host.BaseAddress, relative);
            StatusText.Text = $"内容源：{_host.BaseAddress}（{upstream} 反代；公告页由官方 SDK 页面自己拉取）";
        }
        catch (Exception ex)
        {
            ErrorText.Visibility = Visibility.Visible;
            ErrorText.Text = $"公告页起不来：{ex.Message}";
        }
    }


    private void StopHost()
    {
        _host?.Dispose();
        _host = null;
    }
}
