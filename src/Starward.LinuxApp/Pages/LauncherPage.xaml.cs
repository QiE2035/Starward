using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Starward.Linux;
using Starward.Linux.Games;
using Starward.Linux.Process;
using Starward.Linux.Runtime;

namespace Starward.LinuxApp.Pages;

/// <summary>
/// Launcher page: pick an installed game, check its region, start it through a Proton runtime.
/// Global runtime defaults live on the environment page; this page only overrides per game.
/// </summary>
public sealed partial class LauncherPage : Page
{
    private readonly LinuxPathService _paths = new();
    private readonly RuntimeCatalog _catalog;
    private readonly InstallLocator _installLocator = new();
    private IReadOnlyList<RuntimeEntry> _runtimes = [];
    private IReadOnlyList<GameInstallation> _games = [];
    private System.Diagnostics.Process? _gameProcess;

    public LauncherPage()
    {
        InitializeComponent();
        _catalog = new RuntimeCatalog(new ProtonLocator(), new PrefixMetadataStore(), _paths.PrefixesDirectory);
        LoadRuntimes();
        LoadGames();

        bool hudAvailable = EnvironmentPage.MangoHudLayerPresent();
        HudSwitch.IsEnabled = hudAvailable;
        HudHint.Visibility = hudAvailable ? Visibility.Collapsed : Visibility.Visible;
    }

    // ------------------------------------------------------------------ load

    private void LoadRuntimes()
    {
        _runtimes = _catalog.Runtimes();
        RuntimePicker.ItemsSource = _runtimes.Select(x => $"{x.Runtime.DisplayName} · {x.Runtime.Version}").ToArray();
        if (_runtimes.Count > 0)
        {
            RuntimePicker.SelectedIndex = Math.Max(0, _runtimes.ToList().FindIndex(x => x.IsRecommended));
        }
        else
        {
            RuntimePicker.PlaceholderText = "没有找到 Proton 运行时";
        }
    }

    private void LoadGames()
    {
        _games = _installLocator.Scan();
        GameList.ItemsSource = _games
            .Select(x => new GameRow
            {
                Title = x.Game.DisplayName,
                Subtitle = $"{x.Game.GameId} · {x.GameVersion ?? "未知版本"} · {x.Directory}",
                Channel = x.ChannelLabel,
            })
            .ToArray();
        EmptyHint.Visibility = _games.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        if (_games.Count > 0)
        {
            GameList.SelectedIndex = 0;
        }
        else
        {
            DetailPanel.Visibility = Visibility.Collapsed;
        }
    }

    private GameInstallation? SelectedGame =>
        GameList.SelectedIndex >= 0 && GameList.SelectedIndex < _games.Count ? _games[GameList.SelectedIndex] : null;

    private ProtonRuntime? SelectedRuntime =>
        RuntimePicker.SelectedIndex >= 0 && RuntimePicker.SelectedIndex < _runtimes.Count
            ? _runtimes[RuntimePicker.SelectedIndex].Runtime
            : _runtimes.FirstOrDefault(x => x.IsRecommended)?.Runtime;

    // ------------------------------------------------------------- selection

    private void OnGameSelected(object sender, SelectionChangedEventArgs e)
    {
        var game = SelectedGame;
        if (game is null)
        {
            DetailPanel.Visibility = Visibility.Collapsed;
            return;
        }

        DetailPanel.Visibility = Visibility.Visible;
        GameTitle.Text = $"{game.Game.DisplayName} · {game.GameVersion ?? "未知版本"}";
        GamePathText.Text = game.Directory;
        ChannelText.Text = game.Channel switch
        {
            null => "区服未知（config.ini 里没有 channel）",
            _ => $"当前区服：{game.ChannelLabel}（channel={game.Channel}）",
        };

        bool canSwitch = game.Game.SupportsChannelSwitch;
        SwitchChannelButton.IsEnabled = canSwitch;
        SwitchChannelButton.Content = game.Channel == game.Game.BilibiliChannel ? "切到官服" : "切到 B 服";
        ChannelHint.Text = canSwitch
            ? "切服只改 config.ini 的 channel 一行，原文件会留一份带时间戳的备份。"
            : $"{game.Game.DisplayName} 暂无渠道客户端，区服由客户端本身决定。";

        StatusText.Text = "";
    }

    // ---------------------------------------------------------- actions

    private void OnRescanClick(object sender, RoutedEventArgs e)
    {
        LoadRuntimes();
        LoadGames();
    }

    private void OnRuntimeChanged(object sender, SelectionChangedEventArgs e) => StatusText.Text = "";

    private void OnSwitchChannelClick(object sender, RoutedEventArgs e)
    {
        var game = SelectedGame;
        if (game is null)
        {
            return;
        }

        int target = game.Channel == game.Game.BilibiliChannel ? game.Game.OfficialChannel : game.Game.BilibiliChannel;
        try
        {
            var change = GameConfigIni.SetChannel(game.ConfigPath, target);
            StatusText.Text = $"已改为 channel={change.NewChannel}（原 {change.OldChannel?.ToString() ?? "无"}）。备份：{change.BackupPath}";
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            StatusText.Text = $"切换失败：{ex.Message}";
        }

        LoadGames();
    }

    private async void OnLaunchClick(object sender, RoutedEventArgs e)
    {
        var game = SelectedGame;
        var runtime = SelectedRuntime;
        if (game is null)
        {
            return;
        }

        if (runtime is null)
        {
            StatusText.Text = "没有可用的 Proton 运行时，先在「运行环境」页安装或指定一个。";
            return;
        }

        LaunchButton.IsEnabled = false;
        LaunchProgress.IsActive = true;
        try
        {
            StatusText.Text = await LaunchAsync(game, runtime);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or UnauthorizedAccessException or FileNotFoundException)
        {
            StatusText.Text = $"启动失败：{ex.Message}";
        }
        finally
        {
            LaunchProgress.IsActive = false;
            LaunchButton.IsEnabled = true;
        }
    }

    private async Task<string> LaunchAsync(GameInstallation game, ProtonRuntime runtime)
    {
        var prefixRoot = Path.Combine(_paths.PrefixesDirectory, game.Game.GameId);
        Directory.CreateDirectory(prefixRoot);

        // Proton only needs this to exist; it is not a real Steam installation.
        var clientRoot = Path.Combine(_paths.DataDirectory, "steamclient");
        Directory.CreateDirectory(clientRoot);

        if (await new ProcessWatcher(pollInterval: TimeSpan.FromMilliseconds(500)).IsRunningAsync(Path.Combine(prefixRoot, "pfx")))
        {
            return "这个 prefix 里已经有进程在跑，先关掉再启动。";
        }

        var plan = new ProtonSession().Build(new ProtonLaunchRequest(
            runtime,
            prefixRoot,
            clientRoot,
            game.Directory,
            game.ExecutablePath,
            EnableMangoHud: HudSwitch.IsOn));

        var runner = new ProcessRunner(new RuntimeExecutablePolicy([runtime.RootDirectory]));
        var request = new ProcessRequest(
            new ExecutableSpec(runtime.ProtonScriptPath, "proton"),
            plan.Arguments,
            plan.WorkingDirectory,
            plan.Environment,
            EnvironmentToRemove: plan.EnvironmentToUnset);

        _gameProcess?.Dispose();
        _gameProcess = runner.Start(request, Path.Combine(prefixRoot, "logs"));

        StatusText.Text = "已拉起 proton，等待游戏进程出现…";
        var watcher = new ProcessWatcher(pollInterval: TimeSpan.FromMilliseconds(500));
        bool started = await watcher.WaitForAsync(
            plan.WinePrefix,
            p => p.Executable.EndsWith(game.Game.ExecutableName, StringComparison.OrdinalIgnoreCase),
            TimeSpan.FromSeconds(90));

        return started
            ? $"{game.Game.DisplayName} 已启动。prefix：{plan.WinePrefix}，日志：{Path.Combine(prefixRoot, "logs")}"
            : "proton 已拉起，但 90 秒内没看到游戏进程。日志在 " + Path.Combine(prefixRoot, "logs");
    }

    private sealed class GameRow
    {
        public string Title { get; init; } = "";

        public string Subtitle { get; init; } = "";

        public string Channel { get; init; } = "";
    }
}
