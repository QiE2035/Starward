using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Starward.Linux;
using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.Linux.Hosting;
using Starward.Linux.Runtime;
using Windows.ApplicationModel.DataTransfer;

namespace Starward.LinuxApp.Pages;

/// <summary>
/// “运行环境” page: what runtimes exist, which one is the default, and what prefixes they produced.
/// Per-game settings (region, HUD, extra programs) stay on the game pages.
/// </summary>
public sealed partial class EnvironmentPage : Page
{
    private readonly LinuxPathService _paths = new();
    private readonly RuntimeCatalog _catalog;
    private IReadOnlyList<RuntimeEntry> _runtimes = [];

    public EnvironmentPage()
    {
        InitializeComponent();
        _catalog = new RuntimeCatalog(new ProtonLocator(), new PrefixMetadataStore(), _paths.PrefixesDirectory);
        RunScan();
        _ = FetchVersionsAsync();
        if (Environment.GetEnvironmentVariable("STARWARD_PROBE") == "environment")
        {
            // Probe mode: scroll the official-version section into view for a headless capture.
            Loaded += async (_, _) =>
            {
                await Task.Delay(2500);
                MainScroll.ChangeView(null, 520, null);
            };
        }
    }

    private async void FetchVersion_Click(object sender, RoutedEventArgs e) => await FetchVersionsAsync();

    private async Task FetchVersionsAsync()
    {
        FetchVersionButton.IsEnabled = false;
        VersionHint.Text = "正在查询 HoYoPlay…";
        try
        {
            var client = CoreClientFactory.CreateHoYoPlayClient();
            var ids = new[] { GameBiz.hk4e_cn, GameBiz.hkrpg_cn, GameBiz.nap_cn }
                .Select(biz => GameId.FromGameBiz(biz))
                .Where(id => id is not null)
                .Select(id => id!)
                .ToArray();

            var versions = await CoreClientFactory.GetVersionsAsync(client, ids);
            VersionList.ItemsSource = versions
                .Select(v => new VersionRow
                {
                    Title = v.DisplayName,
                    Subtitle = v.Version is null ? "查询失败" : $"{v.Version}{(v.HasPreDownload ? $"，预下载 {v.PreDownloadVersion}" : "")}",
                })
                .ToArray();

            VersionHint.Text = versions.Count == 0
                ? "查询失败：网络不通或接口变更，稍后重试。"
                : "数据来自米哈游 HoYoPlay 接口，直接复用 Starward.Core 的客户端；这里只做展示，不触发更新。";
        }
        finally
        {
            FetchVersionButton.IsEnabled = true;
        }
    }

    private sealed class VersionRow
    {
        public string Title { get; init; } = "";

        public string Subtitle { get; init; } = "";
    }

    private void RunScan()
    {
        _runtimes = _catalog.Runtimes();

        RuntimeList.ItemsSource = _runtimes
            .Select(x => new RuntimeRow
            {
                Title = $"{x.Runtime.DisplayName} · {x.Runtime.Version}",
                Subtitle = $"{x.Source} — {x.Runtime.RootDirectory}",
                Badge = x.IsRecommended ? "推荐" : "",
                BadgeVisibility = x.IsRecommended ? Visibility.Visible : Visibility.Collapsed,
            })
            .ToArray();
        RuntimeList.Tag = _runtimes.Count == 0
            ? "没有找到 Proton。安装 dwproton 或任何 Proton 兼容层后重新扫描。"
            : $"共 {_runtimes.Count} 个运行时，可用 {_runtimes.Count(x => x.Runtime.IsUsable)} 个。";

        DefaultRuntimePicker.ItemsSource = _runtimes.Select(x => $"{x.Runtime.DisplayName} · {x.Runtime.Version}").ToArray();
        if (_runtimes.Count > 0)
        {
            var recommended = Math.Max(0, _runtimes.ToList().FindIndex(x => x.IsRecommended));
            DefaultRuntimePicker.SelectedIndex = recommended;
        }

        var prefixes = _catalog.Prefixes();
        PrefixList.ItemsSource = prefixes
            .Select(x => new PrefixRow
            {
                Title = x.GameId,
                Subtitle = $"{x.RunnerId ?? "未知运行时"} · {x.RuntimeVersion ?? "—"} · 最近启动 {(x.LastLaunchedAt?.LocalDateTime.ToString("yyyy-MM-dd HH:mm") ?? "从未")}",
                Detail = FormatSize(x.SizeBytes),
            })
            .ToArray();
        PrefixEmptyHint.Visibility = prefixes.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        DiagnosticsText.Text = BuildDiagnostics();
    }

    private string BuildDiagnostics()
    {
        var lines = new List<string>
        {
            $"prefix 目录: {_paths.PrefixesDirectory}",
            $"数据目录: {_paths.DataDirectory}",
        };

        var defaultRuntime = SelectedRuntime();
        if (defaultRuntime is null)
        {
            lines.Add("默认运行时: 未选择");
        }
        else
        {
            lines.Add($"默认运行时: {defaultRuntime.RootDirectory}");
            if (!defaultRuntime.IsUsable)
            {
                lines.Add("⚠ 该运行时缺少 proton 脚本或 files/ 目录，无法启动。");
            }
        }

        lines.Add(MangoHudLayerPresent()
            ? "MangoHud: 宿主已安装 Vulkan 隐式层"
            : "MangoHud: 未检测到 Vulkan 隐式层，HUD 开关会置灰");

        return string.Join(Environment.NewLine, lines);
    }

    /// <summary>MangoHud is a host dependency; the widget greys out when its layer is missing.</summary>
    internal static bool MangoHudLayerPresent(string layerDirectory = "/usr/share/vulkan/implicit_layer.d")
    {
        try
        {
            return Directory.Exists(layerDirectory)
                && Directory.EnumerateFiles(layerDirectory, "MangoHud*.json").Any();
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    private ProtonRuntime? SelectedRuntime()
    {
        int index = DefaultRuntimePicker.SelectedIndex;
        return index >= 0 && index < _runtimes.Count ? _runtimes[index].Runtime : null;
    }

    private static string FormatSize(long bytes) => bytes switch
    {
        >= 1L << 30 => $"{bytes / (double)(1L << 30):F1} GB",
        >= 1L << 20 => $"{bytes / (double)(1L << 20):F0} MB",
        _ => $"{bytes} B",
    };

    private void Rescan_Click(object sender, RoutedEventArgs e) => RunScan();

    private void DefaultRuntime_Changed(object sender, SelectionChangedEventArgs e)
    {
        DiagnosticsText.Text = BuildDiagnostics();
    }

    private void CopyDiagnostics_Click(object sender, RoutedEventArgs e)
    {
        var package = new DataPackage();
        package.SetText(DiagnosticsText.Text);
        Clipboard.SetContent(package);
    }

    private sealed class RuntimeRow
    {
        public string Title { get; init; } = "";

        public string Subtitle { get; init; } = "";

        public string Badge { get; init; } = "";

        public Visibility BadgeVisibility { get; init; }
    }

    private sealed class PrefixRow
    {
        public string Title { get; init; } = "";

        public string Subtitle { get; init; } = "";

        public string Detail { get; init; } = "";
    }
}
