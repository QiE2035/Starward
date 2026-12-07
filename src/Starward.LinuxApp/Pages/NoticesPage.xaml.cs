using System;
using System.Globalization;
using System.Linq;
using Microsoft.UI.Xaml;
using Starward.Core;
using Starward.Core.GameNotice;
using Starward.Linux.Accounts;

namespace Starward.LinuxApp.Pages;

/// <summary>
/// Reads a game's announcements.
/// </summary>
/// <remarks>
/// <para>
/// There is no announcement API in <c>Starward.Core</c>: upstream opens the SDK page in a WebView and lets the
/// page fetch its own list, and this page does the same, from the page's real origin — the SDK page builds
/// absolute URLs from <c>window.location</c>, so running it anywhere but on <c>sdk.mihoyo.com</c> would break
/// its own requests.
/// </para>
/// <para>
/// The account is optional: announcements are public, and the SDK page falls back to a default uid when the
/// query carries 0. Signing in only adds the "your own region" nicety.
/// </para>
/// </remarks>
public sealed partial class NoticesPage : PageBase
{
    public NoticesPage()
    {
        InitializeComponent();
        Loaded += (_, _) => Load();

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
        var uri = new Uri(page);
        try
        {
            NoticeView.Source = uri;
            StatusText.Text = $"内容源：{uri.Host}（公告页由官方 SDK 页面自己拉取）";
        }
        catch (Exception ex)
        {
            ErrorText.Visibility = Visibility.Visible;
            ErrorText.Text = $"公告页起不来：{ex.Message}";
        }
    }

}
