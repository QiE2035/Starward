using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Dapper;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Starward.Core;
using Starward.Linux.Data;
using Starward.Linux.Gacha;

namespace Starward.LinuxApp.Pages;

/// <summary>
/// Gacha: importing a UIGF file and listing what the tables hold.
/// </summary>
/// <remarks>
/// <para>
/// The capture half of this feature reads the gacha URL out of the in-game browser cache, which needs the
/// WebView work; the file half does not, and both halves write the same tables, so this page is useful now
/// and gains the URL path later without changing its shape.
/// </para>
/// <para>
/// The path is a text box rather than a file picker on purpose: the picker goes through the portal, which
/// needs a portal implementation newer than the one the shell has; typing a path works today.
/// </para>
/// </remarks>
public sealed partial class GachaPage : PageBase
{
    public GachaPage()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            RefreshAccounts();
            PrefillInstallBox();
        };
    }


    /// <summary>Fills the folder box with the selected game's install path, when there is one.</summary>
    private void PrefillInstallBox()
    {
        if (!string.IsNullOrEmpty(InstallBox.Text) || !HasGame)
        {
            return;
        }
        string candidate = Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Games", CurrentGameBiz.Value);
        if (Directory.Exists(candidate))
        {
            InstallBox.Text = candidate;
        }
    }


    /// <summary>Reads the wish-history URL from the game cache and syncs through it.</summary>
    private async Task SyncFromCacheAsync()
    {
        if (!HasGame)
        {
            UrlStatus.Text = "先在上面选一个游戏。";
            return;
        }
        GameBiz gameBiz = CurrentGameBiz;
        if (!GachaUrlReader.Supports(gameBiz))
        {
            UrlStatus.Text = $"{gameBiz.Value} 没有内置浏览器缓存，读不到抽卡链接。";
            return;
        }

        string folder = InstallBox.Text?.Trim() ?? string.Empty;
        if (folder.Length == 0 || !Directory.Exists(folder))
        {
            UrlStatus.Text = "游戏目录不存在，检查一下路径。";
            return;
        }

        UrlStatus.Text = "正在读缓存…";
        string? url;
        try
        {
            url = GachaUrlReader.Read(gameBiz, folder);
        }
        catch (IOException ex)
        {
            UrlStatus.Text = $"读缓存失败：{ex.Message}";
            return;
        }
        if (url is null)
        {
            UrlStatus.Text = "缓存里还没有抽卡记录页的链接：在游戏内打开一次抽卡记录，再回来点一次。";
            return;
        }

        UrlStatus.Text = $"已找到链接（{url.Length} 字符），正在向官方接口同步…";
        try
        {
            var service = new GachaFetchService();
            GachaFetchResult result = await service.SyncAsync(gameBiz, url);
            UrlStatus.Text = result.Stored == 0
                ? "接口没有返回新记录。"
                : $"同步完成：写入 {result.Stored} 条（{result.Requests} 次请求，账号 {string.Join("、", result.Uids)}）。";
            RefreshAccounts();
        }
        catch (GachaUrlExpiredException ex)
        {
            UrlStatus.Text = ex.Message;
        }
        catch (Exception ex)
        {
            UrlStatus.Text = $"同步失败：{ex.Message}";
        }
    }


    private void OnReadUrlClick(object sender, RoutedEventArgs e)
    {
        _ = SyncFromCacheAsync();
    }


    /// <summary>Runs the cache read with a folder supplied by the environment, for headless captures.</summary>
    public void ProbeSyncFromCache(string folder)
    {
        InstallBox.Text = folder;
        _ = SyncFromCacheAsync();
    }

    /// <summary>
    /// Runs the import with a path supplied by the environment, for headless captures.
    /// </summary>
    public void ProbeImport(string path)
    {
        PathBox.Text = path;
        _ = ImportAsync();
    }


    /// <summary>Shows the five-star history of the first account, for headless captures.</summary>
    public void ProbePity()
    {
        if (AccountList.ItemsSource is IEnumerable<AccountRow> rows)
        {
            if (rows.FirstOrDefault() is { Game: { } game } first)
            {
                ShowPity(first, game);
            }
        }
    }


    /// <summary>Renders the trend of the first account, for headless captures.</summary>
    public async void ProbeTrend()
    {
        if (AccountList.ItemsSource is IEnumerable<AccountRow> rows
            && rows.FirstOrDefault() is { Game: { } game } first)
        {
            await TrendAsync(first, game);
        }
    }


    /// <summary>Scrolls the page to the end, for headless captures of sections below the fold.</summary>
    public Task ScrollToBottomAsync()
    {
        GachaScroll.ChangeView(null, GachaScroll.ScrollableHeight, null);
        return Task.CompletedTask;
    }


    /// <summary>Runs an export to a path supplied by the environment, for headless captures.</summary>
    public void ProbeExport(string path)
    {
        PathBox.Text = path;
        _ = ExportAsync();
    }


    private void OnImportClick(object sender, RoutedEventArgs e)
    {
        _ = ImportAsync();
    }

    private async Task ExportAsync()
    {
        string path = PathBox.Text.Trim();
        if (path.Length == 0)
        {
            string downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            Directory.CreateDirectory(downloads);
            path = Path.Combine(downloads, $"Starward-UIGF-{DateTime.Now:yyyyMMdd-HHmmss}.json");
            PathBox.Text = path;
        }

        ExportButton.IsEnabled = false;
        try
        {
            int written = await Task.Run(() => UigfExporter.Export(path));
            ImportStatus.Text = written == 0
                ? "表里没有记录可导出。"
                : $"已导出 {written} 条到 {path}";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ImportStatus.Text = ex.Message;
        }
        finally
        {
            ExportButton.IsEnabled = true;
        }
    }


    private void OnExportClick(object sender, RoutedEventArgs e)
    {
        _ = ExportAsync();
    }


    private async Task ImportAsync()
    {
        string path = PathBox.Text.Trim();
        if (path.Length == 0)
        {
            ImportStatus.Text = ListCandidates();
            return;
        }

        ImportButton.IsEnabled = false;
        try
        {
            UigfImportResult result = await Task.Run(() => UigfImporter.Import(path));

            ImportStatus.Text = result.IsEmpty
                ? "文件里没有可导入的记录（缺 uid 或 id）。"
                : $"导入完成：原神 {result.Genshin} · 星穹铁道 {result.StarRail} · 绝区零 {result.ZZZ} · 千星 {result.Beyond}，共 {result.Total} 条。";

            RefreshAccounts();
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            ImportStatus.Text = ex.Message;
        }
        finally
        {
            ImportButton.IsEnabled = true;
        }
    }

    /// <summary>
    /// ~/Downloads is where browsers put these files, so list them instead of asking the user to type a path.
    /// </summary>
    private static string ListCandidates()
    {
        string downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        if (!Directory.Exists(downloads))
        {
            return "请填写 UIGF 文件的完整路径。";
        }

        var files = Directory.EnumerateFiles(downloads, "*.json")
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .Take(5)
            .ToArray();

        return files.Length == 0
            ? $"请填写 UIGF 文件的完整路径（{downloads} 下没有 json）。"
            : "可导入的候选文件：\n" + string.Join("\n", files);
    }

    /// <summary>
    /// Draws one account's chart and writes it next to the database.
    /// </summary>
    /// <remarks>
    /// A file rather than an in-page control: the chart is a Skia bitmap, and the page has no image surface of
    /// its own yet. Writing it where the data lives keeps it next to the database it was built from.
    /// </remarks>
    private void OnChartClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: AccountRow { Game: { } game } row })
        {
            return;
        }

        _ = ChartAsync(row, game);
    }


    private async Task ChartAsync(AccountRow row, string game)
    {
        try
        {
            var biz = GameIdFrom(game);
            string folder = Path.Combine(Paths.DataDirectory, "gacha-charts");
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, $"{game}-{row.Uid}.png");

            var summary = await Task.Run(() => GachaStatistics.Collect(biz));
            using var bitmap = GachaChartRenderer.Render(summary, row.Uid, biz);
            await Task.Run(() =>
            {
                using var data = bitmap.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
                using var stream = File.Create(file);
                data.SaveTo(stream);
            });

            ImportStatus.Text = $"统计图已写入 {file}";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            ImportStatus.Text = ex.Message;
        }
    }


    private async void OnTrendClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: AccountRow { Game: { } game } row })
        {
            return;
        }

        await TrendAsync(row, game);
    }


    /// <summary>
    /// Writes the pull-history trend of one account next to the summary chart.
    /// </summary>
    /// <remarks>
    /// The window is a fixed 30 days so the picture is comparable between accounts; the renderer draws the
    /// date range into the caption, so the choice is visible rather than implied.
    /// </remarks>
    private async Task TrendAsync(AccountRow row, string game)
    {
        try
        {
            var biz = GameIdFrom(game);
            string folder = Path.Combine(Paths.DataDirectory, "gacha-charts");
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, $"{game}-{row.Uid}-trend.png");

            var trend = await Task.Run(() => GachaTrendBuilder.Collect(biz, row.Uid));
            using var bitmap = GachaTrendRenderer.Render(trend, row.Uid, biz);
            await Task.Run(() =>
            {
                using var data = bitmap.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
                using var stream = File.Create(file);
                data.SaveTo(stream);
            });

            ImportStatus.Text = trend.Total == 0
                ? $"近 {trend.Days} 天没有抽卡记录，趋势图仍写入 {file}"
                : $"趋势图已写入 {file}（近 {trend.Days} 天共 {trend.Total} 抽）";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            ImportStatus.Text = ex.Message;
        }
    }


    private void OnPityClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: AccountRow { Game: { } game } row })
        {
            return;
        }

        ShowPity(row, game);
    }


    /// <summary>
    /// The five-star history is text rather than a chart: what a player reads here is "which pull number it
    /// came on", and a row of numbers answers that more precisely than a bar.
    /// </summary>
    private void ShowPity(AccountRow row, string game)
    {
        try
        {
            var biz = GameIdFrom(game);
            var histories = GachaPity.Collect(biz, row.Uid);
            var lines = new List<string>();
            foreach (var history in histories)
            {
                lines.Add($"{PoolName(history.GachaType)} · 共 {history.Entries.Count} 个五星 · "
                          + (history.AveragePulls is { } average ? $"平均 {average:F1} 抽" : "还没有五星")
                          + $" · 当前垫 {history.CurrentPity} 抽");
                foreach (var entry in history.Entries.OrderByDescending(x => x.Time))
                {
                    lines.Add($"    {entry.Time:yyyy-MM-dd HH:mm}  {entry.Name}  第 {entry.Pulls} 抽");
                }
                lines.Add("");
            }

            PityTitle.Text = $"{game} · UID {row.Uid} 的五星记录";
            PityText.Text = lines.Count > 0 ? string.Join('\n', lines).TrimEnd() : "本地还没有这个账号的抽卡记录。";
            PitySection.Visibility = Visibility.Visible;
        }
        catch (Exception ex) when (ex is NotSupportedException or InvalidOperationException)
        {
            ImportStatus.Text = ex.Message;
        }
    }


    /// <summary>Pool ids as the games report them; unknown ids fall back to the raw number rather than guessing.</summary>
    private static string PoolName(int gachaType) => gachaType switch
    {
        1 => "常驻跃迁",
        2 => "角色活动跃迁",
        11 => "角色活动祈愿",
        12 => "武器活动祈愿",
        200 => "常驻祈愿",
        301 => "角色活动祈愿",
        302 => "武器活动祈愿",
        500 => "集录祈愿",
        _ => $"池 {gachaType}",
    };


    private static GameBiz GameIdFrom(string game) => game switch
    {
        "原神" => new GameBiz(GameBiz.hk4e_cn),
        "星穹铁道" => new GameBiz(GameBiz.hkrpg_cn),
        "绝区零" => new GameBiz(GameBiz.nap_cn),
        _ => throw new NotSupportedException($"没有 {game} 的抽卡表"),
    };


    private static readonly Starward.Linux.LinuxPathService Paths = new();


    private void RefreshAccounts()
    {
        var rows = new List<AccountRow>();

        using (var conn = StarwardDatabase.CreateConnection())
        {
            rows.AddRange(Count(conn, "GenshinGachaItem", "原神"));
            rows.AddRange(Count(conn, "StarRailGachaItem", "星穹铁道"));
            rows.AddRange(Count(conn, "ZZZGachaItem", "绝区零"));
        }

        AccountList.ItemsSource = rows;
        AccountsSection.Visibility = rows.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private static IEnumerable<AccountRow> Count(Microsoft.Data.Sqlite.SqliteConnection conn, string table, string game)
    {
        var rows = conn.Query<(long Uid, long Total, long Five)>($"""
            SELECT Uid, COUNT(*), SUM(CASE WHEN RankType = 5 THEN 1 ELSE 0 END) FROM {table} GROUP BY Uid ORDER BY Uid;
            """);

        foreach (var (uid, total, five) in rows)
        {
            yield return new AccountRow
            {
                Game = game,
                Uid = uid,
                Title = $"{game} · {uid}",
                Detail = $"{total} 条记录，五星 {five} 条",
            };
        }
    }


    public sealed class AccountRow
    {
        public string Game { get; init; } = string.Empty;

        public long Uid { get; init; }

        public string Title { get; init; } = string.Empty;

        public string Detail { get; init; } = string.Empty;
    }
}
