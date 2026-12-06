using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Starward.Core;
using Starward.Core.SelfQuery;
using Starward.Linux.SelfQuery;

namespace Starward.LinuxApp.Pages;

/// <summary>
/// The self-help query page: paste the URL from the web page, read the account, sweep the records.
/// </summary>
/// <remarks>
/// <para>
/// Upstream opens this page behind a device-fingerprint login flow in the web view. That flow is not the
/// point of the feature — the query itself is a plain HTTP endpoint that authenticates with the url the
/// page hands you — so this page asks for the url directly and never touches the web view.
/// </para>
/// <para>
/// Only one game per page: the item tables are per game, and mixing three of them in one grid makes the
/// numbers harder to read than the extra click costs.
/// </para>
/// </remarks>
public sealed partial class SelfQueryPage : PageBase
{
    private static readonly IReadOnlyDictionary<GameBiz, string> GameLabels = new Dictionary<GameBiz, string>
    {
        [GameBiz.hk4e_cn] = "原神 · 国服",
        [GameBiz.hk4e_global] = "原神 · 国际服",
        [GameBiz.hk4e_bilibili] = "原神 · B 服",
        [GameBiz.hkrpg_cn] = "崩坏：星穹铁道 · 国服",
        [GameBiz.hkrpg_global] = "崩坏：星穹铁道 · 国际服",
        [GameBiz.nap_cn] = "绝区零 · 国服",
        [GameBiz.nap_global] = "绝区零 · 国际服",
    };

    private SelfQueryService? _service;

    private GameBiz _biz = GameBiz.hk4e_cn;

    private long _uid;

    public SelfQueryPage() => InitializeComponent();

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _biz = HasGame ? CurrentGameBiz : new GameBiz(GameBiz.hk4e_cn);
        _service = new SelfQueryService();
        GameLabel.Text = GameLabels.TryGetValue(_biz, out var label) ? label : $"{_biz}（该游戏不支持自助查询）";
        SyncButton.IsEnabled = SyncAllButton.IsEnabled = SupportsQuery(_biz);
        LoadUids();
    }

    private static bool SupportsQuery(GameBiz biz)
        => biz.Game is "hk4e" or "hkrpg" or "nap";

    private void SetStatus(string text, bool busy = false)
    {
        StatusText.Text = text;
        Progress.IsActive = busy;
        InitializeButton.IsEnabled = !busy;
        SyncButton.IsEnabled = SyncAllButton.IsEnabled = !busy && _service?.UserInfo is not null;
    }

    private void LoadUids()
    {
        if (_service is null)
        {
            return;
        }

        var uids = AllUids(_service, _biz);
        UidPicker.ItemsSource = uids.Select(x => x.ToString()).ToList();
        EmptyHint.Visibility = uids.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (uids.Count > 0)
        {
            UidPicker.SelectedIndex = 0;
        }
        else
        {
            ShowTotals(NullTotals());
        }
    }

    private static List<long> AllUids(SelfQueryService service, GameBiz biz)
        => biz.Game switch
        {
            "hk4e" => service.GetGenshinUids(),
            "hkrpg" => service.GetStarRailUids(),
            "nap" => service.GetZZZUids(),
            _ => [],
        };

    private void OnUidChanged(object sender, SelectionChangedEventArgs e)
    {
        if (UidPicker.SelectedItem is string text && long.TryParse(text, out var uid))
        {
            _uid = uid;
            RefreshTotals();
        }
    }

    private void RefreshTotals()
    {
        if (_service is null)
        {
            return;
        }

        ShowTotals(_biz.Game switch
        {
            "hk4e" => GenshinTotals(_service, _uid),
            "hkrpg" => StarRailTotals(_service, _uid),
            "nap" => ZZZTotals(_service, _uid),
            _ => NullTotals(),
        });
    }

    private static List<(string Label, long Add, long Sub)> NullTotals() => [];

    private static List<(string Label, long Add, long Sub)> GenshinTotals(SelfQueryService service, long uid)
        => Enum.GetValues<GenshinQueryType>()
            .Where(x => x is not GenshinQueryType.None)
            .Select(x => (Label(x), service.GetGenshinQueryItemsNumSum(uid, x)))
            .Select(x => (x.Item1, x.Item2.Add, x.Item2.Sub))
            .ToList();

    private static List<(string Label, long Add, long Sub)> StarRailTotals(SelfQueryService service, long uid)
        => Enum.GetValues<StarRailQueryType>()
            .Where(x => x is not StarRailQueryType.None)
            .Select(x => (Label(x), service.GetStarRailQueryItemsNumSum(uid, x)))
            .Select(x => (x.Item1, x.Item2.Add, x.Item2.Sub))
            .ToList();

    private static List<(string Label, long Add, long Sub)> ZZZTotals(SelfQueryService service, long uid)
        => Enum.GetValues<ZZZQueryType>()
            .Where(x => x is not ZZZQueryType.None)
            .Select(x => (Label(x), service.GetZZZQueryItemsNumSum(uid, x)))
            .Select(x => (x.Item1, x.Item2.Add, x.Item2.Sub))
            .ToList();

    private static string Label(Enum value) => value switch
    {
        GenshinQueryType.Crystal => "创世结晶",
        GenshinQueryType.Primogem => "原石",
        GenshinQueryType.Resin => "原粹树脂",
        StarRailQueryType.Dreams => "星琼",
        StarRailQueryType.Stellar => "星轨专票",
        StarRailQueryType.Power => "开拓力",
        ZZZQueryType.Monochrome => "菲林",
        ZZZQueryType.Ploychrome => "调律",
        ZZZQueryType.Battery => "电量",
        ZZZQueryType.PurchaseGift => "礼包购买",
        _ => value.ToString(),
    };

    private void ShowTotals(List<(string Label, long Add, long Sub)> totals)
    {
        TotalsPanel.Children.Clear();
        if (totals.Count == 0)
        {
            TotalsPanel.Children.Add(new TextBlock { Text = "暂无记录", Opacity = 0.6, FontSize = 12 });
            return;
        }

        foreach (var (label, add, sub) in totals)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
            row.Children.Add(new TextBlock { Text = label, Width = 160 });
            row.Children.Add(new TextBlock { Text = $"+{add}", Width = 100 });
            row.Children.Add(new TextBlock { Text = sub.ToString(), Opacity = sub == 0 ? 0.4 : 1 });
            TotalsPanel.Children.Add(row);
        }
    }

    private async void OnInitializeClick(object sender, RoutedEventArgs e)
    {
        if (_service is null)
        {
            return;
        }

        string url = QueryUrlBox.Text?.Trim() ?? "";
        if (url.Length == 0)
        {
            SetStatus("先粘贴查询链接。");
            return;
        }

        try
        {
            SetStatus("正在读取账号…", busy: true);
            await _service.InitializeAsync(url, _biz);
            var info = _service.UserInfo;
            SetStatus($"已读取 UID {info?.Uid}（{info?.Nickname}）");
            LoadUids();
            RefreshTotals();
        }
        catch (Exception ex)
        {
            SetStatus($"读取失败：{ex.Message}");
        }
    }

    private async void OnSyncClick(object sender, RoutedEventArgs e) => await SyncAsync(all: false);

    private async void OnSyncAllClick(object sender, RoutedEventArgs e) => await SyncAsync(all: true);

    private async Task SyncAsync(bool all)
    {
        if (_service is null || _uid == 0)
        {
            SetStatus("先读取账号并选定 UID。");
            return;
        }

        try
        {
            SetStatus(all ? "正在整月重取…" : "正在同步…", busy: true);
            var progress = new Progress<int>(page => StatusText.Text = $"已取 {page} 页…");
            await SyncCurrentGameAsync(progress, all);
            SetStatus(all ? "整月重取完成。" : "同步完成。");
            RefreshTotals();
            DetailText.Text = $"上次同步：{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss}";
        }
        catch (Exception ex)
        {
            SetStatus($"同步失败：{ex.Message}");
        }
    }

    private async Task SyncCurrentGameAsync(IProgress<int> progress, bool all)
    {
        switch (_biz.Game)
        {
            case "hk4e":
                foreach (var type in Enum.GetValues<GenshinQueryType>().Where(x => x is not GenshinQueryType.None))
                {
                    await _service!.UpdateGenshinQueryItemsAsync(type, progress, all);
                }
                break;
            case "hkrpg":
                foreach (var type in Enum.GetValues<StarRailQueryType>().Where(x => x is not StarRailQueryType.None))
                {
                    await _service!.UpdateStarRailQueryItemsAsync(type, progress, all);
                }
                break;
            case "nap":
                foreach (var type in Enum.GetValues<ZZZQueryType>().Where(x => x is not ZZZQueryType.None))
                {
                    await _service!.UpdateZZZQueryItemsAsync(type, progress, all);
                }
                break;
        }
    }
}
