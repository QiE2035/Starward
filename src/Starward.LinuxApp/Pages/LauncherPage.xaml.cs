using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.Linux;
using Starward.Linux.Games;
using Starward.Linux.GameInstall;
using Starward.Linux.GameSetting;
using Starward.Linux.Registry;
using Starward.Linux.Hosting;
using Starward.Linux.Hosting;
using Starward.Linux.Interop;
using Tmds.DBus.Protocol;
using Starward.Linux.Process;
using Starward.Linux.PlayTime;
using Starward.Linux.Runtime;

namespace Starward.LinuxApp.Pages;

/// <summary>
/// Launcher page: pick an installed game, check its region, start it through a Proton runtime.
/// Global runtime defaults live on the environment page; this page only overrides per game.
/// </summary>
public sealed partial class LauncherPage : PageBase
{
    private readonly LinuxPathService _paths = new();

    /// <summary>Where a new install would go: ~/Games, the same root the scanner reads.</summary>
    private readonly string _gamesRoot = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Games");
    private readonly RuntimeCatalog _catalog;
    private readonly GameSelector _selector = new();
    private IReadOnlyList<RuntimeEntry> _runtimes = [];
    private IReadOnlyList<GameInstallation> _games = [];
    private readonly ExtraProgramStore _extraStore;
    private IReadOnlyList<ExtraProgram> _extras = [];

    private readonly GameIconService _iconService;

    private InstallService? _installer;

    private bool _pollingInstall;
    private System.Diagnostics.Process? _gameProcess;

    public LauncherPage()
    {
        InitializeComponent();
        _extraStore = new ExtraProgramStore(_paths.DataDirectory);
        _iconService = new GameIconService(Path.Combine(_paths.DataDirectory, "icons"));
        InstallPathBox.Text = _gamesRoot;
        _catalog = new RuntimeCatalog(new ProtonLocator(), new PrefixMetadataStore(), _paths.PrefixesDirectory);
        LoadRuntimes();
        LoadGames();
        LoadExtras();

        if (Environment.GetEnvironmentVariable("STARWARD_PROBE") is "extras" or "cloud")
        {

            // Probe hook: scroll to the bottom so the extras section can be captured headlessly.
            Loaded += async (_, _) =>
            {
                // Let the layout settle, then jump to the bottom: the extras section is the only
                // thing below the fold, and headless captures cannot scroll.
                await Task.Delay(1500);
                MainScroll.ChangeView(null, Environment.GetEnvironmentVariable("STARWARD_PROBE_OFFSET") is { } raw && double.TryParse(raw, out var offset) ? offset : double.MaxValue, null);
            };
        }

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
        _games = _selector.All().Select(x => x.Installation).ToList();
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
            GameList.SelectedIndex = Math.Max(0, _games.ToList().FindIndex(x => HasGame && x.Game.GameId == CurrentGameBiz.Value));
        }
        else
        {
            DetailPanel.Visibility = Visibility.Collapsed;
        }
    }

    private void OnNoticesClick(object sender, RoutedEventArgs e)
    {
        if (HasGame)
        {
            Frame.Navigate(typeof(NoticesPage), CurrentGameBiz);
        }
    }


    private void OnOpenInWindowClick(object sender, RoutedEventArgs e)
    {
        var game = SelectedGame;
        if (game is null)
        {
            return;
        }

        // Same page, same parameter, own window: the window is the only difference.
        SecondaryWindow.Open(typeof(LauncherPage), new GameBiz(game.Game.GameId), $"Starward · {game.Game.DisplayName}");
    }

    /// <summary>
    /// Cloud games are browser pages, not installed clients, so "play" is a URL. The button carries
    /// the same per-game mapping the Windows card uses and stays disabled for games without one.
    /// </summary>
    /// <summary>
    /// Ask the launcher API what a fresh install of the selected game would cost. This is metadata
    /// only: it downloads nothing, which is why the numbers can be shown before any install exists.
    /// </summary>
    /// <summary>Probe entry point: same code path as the button, without a pointer.</summary>
    public Task ProbeInstallInfoAsync() => QueryInstallInfoAsync();

    /// <summary>Probe helper: the install block sits below the fold at the default window size.</summary>
    public void ProbeScrollToInstallInfo() => InstallInfoButton.StartBringIntoView(new BringIntoViewOptions { VerticalAlignmentRatio = 0.1 });

    private async void OnInstallInfoClick(object sender, RoutedEventArgs e) => await QueryInstallInfoAsync();

    private async Task QueryInstallInfoAsync()
    {
        if (SelectedGame is not { } selected)
        {
            return;
        }

        InstallInfoButton.IsEnabled = false;
        InstallInfoProgress.IsActive = true;
        InstallInfoText.Text = "正在向启动器查询…";
        try
        {
            var biz = new GameBiz(selected.Game.GameId);
            GameId? gameId = GameId.FromGameBiz(biz);
            if (gameId is null)
            {
                InstallInfoText.Text = "启动器接口不认识这个游戏。";
                return;
            }

            using var http = CoreClientFactory.CreateHttpClient();
            var client = CoreClientFactory.CreateHoYoPlayClient(http);
            var packages = await client.GetGamePackageAsync([gameId]);
            var package = packages.FirstOrDefault();
            if (package is null)
            {
                InstallInfoText.Text = "启动器没有返回这个游戏的安装包信息。";
                return;
            }

            InstallPlan plan = InstallPlanner.Build(package, biz, includeAudio: false);
            long free = InstallPlanner.FreeBytes(_gamesRoot);
            InstallInfoText.Text =
                $"最新 {plan.Version}：{plan.Archives.Count} 个压缩包，下载 {Format(plan.DownloadBytes)}，"
                + $"解压后占 {Format(plan.RequiredBytes)}；{_gamesRoot} 剩余 {Format(free)}"
                + $"（{(InstallPlanner.HasRoom(plan, _gamesRoot) ? "空间够" : "空间不足")}）。"
                + "语音包另算，每个语种十几 G。";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException or IOException)
        {
            InstallInfoText.Text = $"查询失败：{ex.Message}";
        }
        finally
        {
            InstallInfoButton.IsEnabled = true;
            InstallInfoProgress.IsActive = false;
        }
    }

    private static string Format(long bytes) => bytes >= 1L << 30
        ? $"{bytes / (double)(1L << 30):F1} G"
        : $"{bytes / (double)(1L << 20):F0} M";

    private async void OnCloudGameClick(object sender, RoutedEventArgs e)
    {
        if (CurrentGameBiz.Value is not { } biz || Starward.Linux.Games.CloudGameService.GetDownloadUrl(biz) is not { } url)
        {
            return;
        }

        try
        {
            using var connection = new DBusConnection(DBusAddress.Session);
            await connection.ConnectAsync();
            await OpenUriPortal.OpenAsync(connection, url);
            Logger.Info($"opened the cloud game page {url}");
        }
        catch (Exception ex) when (ex is InvalidOperationException or TimeoutException or OperationCanceledException or System.IO.IOException)
        {
            Logger.Warn($"cloud game page did not open: {ex.Message}");
        }
    }


    private void OnSelfQueryClick(object sender, RoutedEventArgs e)
    {
        var game = SelectedGame;
        if (game is null)
        {
            return;
        }

        Frame.Navigate(typeof(SelfQueryPage), new GameBiz(game.Game.GameId));
    }


    private GameInstallation? SelectedGame =>
        GameList.SelectedIndex >= 0 && GameList.SelectedIndex < _games.Count ? _games[GameList.SelectedIndex] : null;

    private ProtonRuntime? SelectedRuntime =>
        RuntimePicker.SelectedIndex >= 0 && RuntimePicker.SelectedIndex < _runtimes.Count
            ? _runtimes[RuntimePicker.SelectedIndex].Runtime
            : _runtimes.FirstOrDefault(x => x.IsRecommended)?.Runtime;

    private void LoadExtras()
    {
        _extras = _extraStore.Load();
        ExtraProgramList.ItemsSource = _extras
            .Select(x => new ExtraRow
            {
                Title = string.IsNullOrEmpty(x.Name) ? x.Path : x.Name,
                Subtitle = $"{x.Timing switch { ExtraProgramTiming.Manual => "手动", _ => "随游戏启动" }}{(x.Enabled ? "" : " · 已停用")} · {x.Path}",
                Path = x.Path,
                ManualVisibility = x.Timing == ExtraProgramTiming.Manual ? Visibility.Visible : Visibility.Collapsed,
            })
            .ToArray();
    }

    // ------------------------------------------------------------- selection

    private void OnGameSelected(object sender, SelectionChangedEventArgs e)
    {
                ShowPlayTime();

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
        CloudGameButton.IsEnabled = CloudGameService.GetDownloadUrl(game.Game.GameId) is not null;
        CloudGameButton.Content = CloudGameService.IsRunning(game.Game.GameId) ? "云游戏（已在运行）" : "云游戏";
        ChannelHint.Text = canSwitch
            ? "切服只改 config.ini 的 channel 一行，原文件会留一份带时间戳的备份。"
            : $"{game.Game.DisplayName} 暂无渠道客户端，区服由客户端本身决定。";

        StatusText.Text = "";
        PlanText.Text = "";
        LoadVoiceLanguage(game);
        LoadGraphics(game);
        UpdateDebugShellHint();
        InstallPathBox.Text = game.Directory;
        InstallText.Text = "";
        _ = ShowGameIconAsync(game);
    }

    private void OnPlanClick(object sender, RoutedEventArgs e) => _ = ShowPlanAsync();


    /// <summary>
    /// Starts (or resumes) an install for the selected game using the upstream pipeline.
    /// </summary>
    /// <remarks>
    /// The pipeline is the same code the Windows build runs: this only creates the request and then polls it,
    /// because it reports progress by being asked rather than through events.
    /// </remarks>
    private async void OnInstallClick(object sender, RoutedEventArgs e)
    {
        var game = SelectedGame;
        if (game is null)
        {
            return;
        }

        string target = string.IsNullOrWhiteSpace(InstallPathBox.Text) ? game.Directory : InstallPathBox.Text.Trim();
        GameId? gameId = GameId.FromGameBiz(new GameBiz(game.Game.GameId));
        if (gameId is null)
        {
            InstallText.Text = $"{game.Game.GameId} 不在官方游戏清单里，无法安装。";
            return;
        }

        try
        {
            _installer ??= new InstallService();
            await _installer.InitializeAsync();
            InstallSnapshot snapshot = await _installer.StartAsync(gameId, target);
            InstallText.Text = snapshot.Describe();
            PauseInstallButton.IsEnabled = true;
            StopInstallButton.IsEnabled = true;
            Logger.Info($"install started for {snapshot.GameBiz} into {snapshot.InstallPath}");
            StartInstallPolling(gameId);
        }
        catch (Exception ex) when (ex is ArgumentException or HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            InstallText.Text = "无法开始安装：" + ex.Message;
            Logger.Warn($"install did not start: {ex.Message}");
        }
    }


    private async void OnUninstallClick(object sender, RoutedEventArgs e)
    {
        if (GameList.SelectedItem is not GameInstallation game)
        {
            return;
        }
        string target = string.IsNullOrWhiteSpace(InstallPathBox.Text) ? game.Directory : InstallPathBox.Text.Trim();
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "卸载游戏",
            Content = $"将删除 {target}\n\n账号、prefix、截图目录之外的配置都会保留。",
            PrimaryButtonText = "删除",
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Close,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }
        try
        {
            UninstallButton.IsEnabled = false;
            InstallText.Text = $"正在删除 {target} …";
            _installer ??= new InstallService();
            UninstallResult result = await _installer.UninstallAsync(CurrentCoreGameId(), target, Path.Combine(game.Directory, "ScreenShot"), Path.Combine(_paths.DataDirectory, "screenshots-backup", game.Game.GameId));
            InstallText.Text = result.Success ? "已删除安装目录。" : $"删除失败：{result.Error}";
            if (result.Success)
            {
                LoadGames();
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or ArgumentException)
        {
            InstallText.Text = $"删除失败：{ex.Message}";
        }
        finally
        {
            UninstallButton.IsEnabled = true;
        }
    }


    private void OnPauseInstallClick(object sender, RoutedEventArgs e)
    {
        if (_installer is null || CurrentCoreGameId() is not { } gameId)
        {
            return;
        }

        InstallSnapshot snapshot = _installer.Pause(gameId, InstallPathBox.Text.Trim());
        InstallText.Text = snapshot.Describe();
        PauseInstallButton.IsEnabled = false;
    }


    /// <summary>Headless hook: starts an install into <c>STARWARD_PROBE_INSTALL_DIR</c>.</summary>
    public void ProbeInstall()
    {
        InstallPathBox.Text = Environment.GetEnvironmentVariable("STARWARD_PROBE_INSTALL_DIR") ?? InstallPathBox.Text;
        OnInstallClick(this, new RoutedEventArgs());
    }


    /// <summary>Headless hook: stops whatever install is running.</summary>
    /// <summary>Deletes a throwaway folder without the confirmation dialog, for headless checks.</summary>
    public async void ProbeUninstall()
    {
        string? target = Environment.GetEnvironmentVariable("STARWARD_PROBE_UNINSTALL_DIR");
        if (string.IsNullOrWhiteSpace(target) || CurrentCoreGameId() is not { } gameId)
        {
            return;
        }
        _installer ??= new InstallService();
        UninstallResult result = await _installer.UninstallAsync(gameId, target);
        InstallText.Text = result.Success ? $"已删除 {target}" : $"删除失败：{result.Error}";
        Logger.Info($"probe uninstall {target}: {result.Success} {result.Error}");
    }


    public void ProbeStopInstall() => OnStopInstallClick(this, new RoutedEventArgs());


    private void OnStopInstallClick(object sender, RoutedEventArgs e)
    {
        if (_installer is null || CurrentCoreGameId() is not { } gameId)
        {
            return;
        }

        InstallSnapshot snapshot = _installer.Stop(gameId, InstallPathBox.Text.Trim());
        InstallText.Text = snapshot.Describe();
        PauseInstallButton.IsEnabled = false;
        StopInstallButton.IsEnabled = false;
    }


    private GameId? CurrentCoreGameId() =>
        SelectedGame is { } game ? GameId.FromGameBiz(new GameBiz(game.Game.GameId)) : null;


    /// <summary>Refreshes the pipeline's progress until the task leaves the running states.</summary>
    private void StartInstallPolling(GameId gameId)
    {
        if (_pollingInstall)
        {
            return;
        }

        _pollingInstall = true;
        _ = Task.Run(async () =>
        {
            try
            {
                while (_installer is not null)
                {
                    await Task.Delay(500).ConfigureAwait(false);
                    InstallSnapshot? snapshot = _installer.Find(gameId);
                    if (snapshot is null)
                    {
                        break;
                    }

                    DispatcherQueue.TryEnqueue(() =>
                    {
                        InstallText.Text = snapshot.Describe();
                        PauseInstallButton.IsEnabled = snapshot.IsRunning;
                        StopInstallButton.IsEnabled = snapshot.IsRunning;
                    });

                    if (!snapshot.IsRunning)
                    {
                        Logger.Info($"install task for {snapshot.GameBiz} ended: {snapshot.State} {snapshot.Error}");
                        break;
                    }
                }
            }
            catch (Exception ex) when (ex is ObjectDisposedException or InvalidOperationException)
            {
                Logger.Warn($"install polling stopped: {ex.Message}");
            }
            finally
            {
                _pollingInstall = false;
            }
        });
    }


    /// <summary>
    /// Shows the API's icon for the selected game, fetching it the first time.
    /// </summary>
    /// <remarks>
    /// Icons are not part of an install, they come from the launcher API, so the cache under the data directory is
    /// the only source. A failed fetch is not worth surfacing: the slot simply stays hidden.
    /// </remarks>
    private async Task ShowGameIconAsync(GameInstallation game)
    {
        try
        {
            var biz = new GameBiz(game.Game.GameId);
            GameIcon? icon = _iconService.Cached(biz);
            if (icon is null)
            {
                GameIconBorder.Visibility = Visibility.Collapsed;
                GameIconHint.Visibility = Visibility.Collapsed;
                HoYoPlayClient client = CoreClientFactory.CreateHoYoPlayClient();
                IReadOnlyList<GameInfo> infos = await client.GetGameInfoAsync();
                GameInfo? info = infos.FirstOrDefault(x => x.GameBiz.Value == biz.Value);
                if (info is not null)
                {
                    icon = await _iconService.GetAsync(info);
                }
            }

            if (icon is null || game.Game.GameId != biz.Value)
            {
                return;
            }

            var bitmap = new BitmapImage();
            await using (var stream = File.OpenRead(icon.Path))
            {
                await bitmap.SetSourceAsync(stream.AsRandomAccessStream());
            }

            // The selection can change while the download runs; only apply it to the game still on screen.
            if (SelectedGame?.Game.GameId != biz.Value)
            {
                return;
            }

            GameIconImage.Source = bitmap;
            GameIconBorder.Visibility = Visibility.Visible;
            GameIconHint.Visibility = Visibility.Collapsed;
            Logger.Info($"showed the icon for {biz.Value} ({icon.Bytes} bytes)");
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidOperationException or ArgumentException)
        {
            GameIconBorder.Visibility = Visibility.Collapsed;
            Logger.Warn($"could not show the icon for {game.Game.GameId}: {ex.Message}");
        }
    }


    /// <summary>The prefix's <c>user.reg</c>, which is where the game keeps its own settings.</summary>
    /// <summary>Opens the selected game's cloud page, for headless checks of the portal call.</summary>
    public void ProbeCloud()
    {
        OnCloudGameClick(this, new RoutedEventArgs());
    }


    /// <summary>Applies a size given as "2560x1440" or "2560x1440w", for headless checks of the write path.</summary>
    public void ProbeApplyResolution(string spec)
    {
        bool full = !spec.EndsWith('w');
        string[] parts = spec.TrimEnd('w').Split('x');
        if (parts.Length != 2)
        {
            return;
        }

        ResWidthBox.Text = parts[0];
        ResHeightBox.Text = parts[1];
        FullscreenCheck.IsChecked = full;
        OnSaveGraphicsClick(this, new RoutedEventArgs());
    }


    /// <summary>Scrolls to the end of the page, for headless captures of the sections below the fold.</summary>
    public void ScrollToBottom()
    {
        // Scrolls just enough to put the graphics row on screen; ChangeView to the very bottom overshoots it
        // because the extras section is longer than one viewport.
        GraphicsHint.StartBringIntoView();
    }


    private string UserRegistryPath(GameInstallation game)
        => Path.Combine(_paths.PrefixDirectory(game.Game.GameId), "pfx", "user.reg");


    private bool _voiceLoading;


    /// <summary>
    /// Fills the voice-language list from the prefix. A prefix only appears after the first launch, so the
    /// control stays empty with a hint until then rather than inventing a value.
    /// </summary>
    private void LoadVoiceLanguage(GameInstallation game)
    {
        _voiceLoading = true;
        try
        {
            VoiceBox.ItemsSource = null;
            VoiceBox.SelectedIndex = -1;
            VoiceBox.IsEnabled = false;

            var biz = new GameBiz(game.Game.GameId);
            if (!VoiceLanguageSetting.IsSupported(biz))
            {
                VoiceHint.Text = $"{game.Game.DisplayName} 的语音语言不写在注册表里。";
                return;
            }

            string regPath = UserRegistryPath(game);
            if (!File.Exists(regPath))
            {
                VoiceHint.Text = "这个游戏还没有前缀，启动一次后再来设置。";
                return;
            }

            WineRegistryFile file = WineRegistryFile.Load(regPath);
            var options = Enum.GetValues<VoiceLanguage>()
                .Select(x => new VoiceOption(x, VoiceLanguageSetting.DisplayName(x)))
                .ToList();
            VoiceBox.ItemsSource = options;
            VoiceLanguage? current = VoiceLanguageSetting.Get(file, biz);
            VoiceBox.SelectedItem = options.FirstOrDefault(x => x.Language == current);
            VoiceBox.IsEnabled = true;
            VoiceHint.Text = current is null ? "注册表里还没有语音语言。" : $"当前：{VoiceLanguageSetting.DisplayName(current.Value)}";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            VoiceHint.Text = "读取前缀失败：" + ex.Message;
        }
        finally
        {
            _voiceLoading = false;
        }
    }


    /// <summary>
    /// Window size and frame cap live in the prefix registry; like the voice setting, nothing can be shown
    /// until the game has written them once.
    /// </summary>
    private void LoadGraphics(GameInstallation game)
    {
        FpsBox.ItemsSource = null;
        FpsBox.Visibility = Visibility.Collapsed;
        HdrCheck.Visibility = Visibility.Collapsed;
        var biz = new GameBiz(game.Game.GameId);
        if (!GraphicsSetting.IsSupported(biz))
        {
            GraphicsHint.Text = $"{game.Game.DisplayName} 的画面设置不写在注册表里。";
            SaveGraphicsButton.IsEnabled = false;
            return;
        }

        string regPath = UserRegistryPath(game);
        if (!File.Exists(regPath))
        {
            GraphicsHint.Text = "这个游戏还没有前缀，启动一次后再来设置。";
            SaveGraphicsButton.IsEnabled = false;
            return;
        }

        try
        {
            WineRegistryFile file = WineRegistryFile.Load(regPath);
            ResolutionSetting? current = GraphicsSetting.GetResolution(file, biz);
            ResWidthBox.Text = (current?.Width ?? 1920).ToString();
            ResHeightBox.Text = (current?.Height ?? 1080).ToString();
            FullscreenCheck.IsChecked = current?.IsFullScreen ?? true;

            int? fps = GraphicsSetting.GetTargetFps(file, biz);
            if (fps is not null)
            {
                var options = new[] { 30, 60, 120 };
                FpsBox.ItemsSource = options.Select(x => $"{x} 帧").ToList();
                FpsBox.SelectedIndex = Array.IndexOf(options, fps.Value) is var index and >= 0 ? index : 1;
                FpsBox.Visibility = Visibility.Visible;
            }

            if (GraphicsSetting.SupportsHdr(biz))
            {
                // Unset means the game never turned it on, which reads as "off" rather than unknown.
                HdrCheck.IsChecked = GraphicsSetting.GetHdr(file, biz) == true;
                HdrCheck.Visibility = Visibility.Visible;
            }

            SaveGraphicsButton.IsEnabled = true;
            GraphicsHint.Text = current is null
                ? "注册表里还没有画面设置，保存会写一份进去。"
                : $"当前：{current.Describe()}" + (fps is null ? "" : $" · {fps} 帧");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            GraphicsHint.Text = "读取前缀失败：" + ex.Message;
            SaveGraphicsButton.IsEnabled = false;
        }
    }


    private void OnSaveGraphicsClick(object sender, RoutedEventArgs e)
    {
        var game = SelectedGame;
        if (game is null)
        {
            return;
        }

        var biz = new GameBiz(game.Game.GameId);
        if (!int.TryParse(ResWidthBox.Text, out int width) || !int.TryParse(ResHeightBox.Text, out int height)
            || width < 640 || height < 480)
        {
            GraphicsHint.Text = "宽高要是数字，且不小于 640 × 480。";
            return;
        }

        try
        {
            string regPath = UserRegistryPath(game);
            WineRegistryFile file = WineRegistryFile.Load(regPath);
            GraphicsSetting.SetResolution(file, biz, new ResolutionSetting(width, height, FullscreenCheck.IsChecked == true));
            if (HdrCheck.Visibility == Visibility.Visible)
            {
                GraphicsSetting.SetHdr(file, biz, HdrCheck.IsChecked == true);
            }
            if (FpsBox.Visibility == Visibility.Visible && FpsBox.SelectedIndex >= 0)
            {
                int fps = FpsBox.SelectedIndex switch { 0 => 30, 2 => 120, _ => 60 };
                GraphicsSetting.SetTargetFps(file, biz, fps);
            }
            file.Save(regPath);
            GraphicsHint.Text = $"已写入 {new ResolutionSetting(width, height, FullscreenCheck.IsChecked == true).Describe()}（下次启动生效）。";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            GraphicsHint.Text = "写入前缀失败：" + ex.Message;
        }
    }


    private async void OnVoiceChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_voiceLoading || VoiceBox.SelectedItem is not VoiceOption option)
        {
            return;
        }
        var game = SelectedGame;
        if (game is null)
        {
            return;
        }

        string regPath = UserRegistryPath(game);
        VoiceHint.Text = "正在写入…";
        try
        {
            // The game must not be running: wine rewrites user.reg when the prefix shuts down, which would
            // silently drop a change made underneath it.
            if (new ProcessWatcher().IsRunningAsync(Path.Combine(_paths.PrefixDirectory(game.Game.GameId), "pfx")).GetAwaiter().GetResult())
            {
                VoiceHint.Text = "游戏正在运行，退出后再改。";
                return;
            }

            WineRegistryFile file = WineRegistryFile.Load(regPath);
            if (!VoiceLanguageSetting.Set(file, new GameBiz(game.Game.GameId), option.Language))
            {
                VoiceHint.Text = "这个游戏不支持在这里设置。";
                return;
            }
            file.Save(regPath);
            VoiceHint.Text = $"已设为{VoiceLanguageSetting.DisplayName(option.Language)}，下次启动生效。";
            Logger.Info($"voice language {game.Game.GameId} -> {option.Language} ({regPath})");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            VoiceHint.Text = "写入失败：" + ex.Message;
        }
    }


    private sealed record VoiceOption(VoiceLanguage Language, string Name)
    {
        public override string ToString() => Name;
    }


    /// <summary>
    /// Asks the package API what updating this game would cost. Nothing is downloaded: the plan is
    /// the installer's estimate, which is all the launcher needs before it hands over to a real install.
    /// </summary>
    private async Task ShowPlanAsync()
    {
        var game = SelectedGame;
        if (game is null)
        {
            return;
        }

        PlanButton.IsEnabled = false;
        PlanText.Text = "正在查询更新…";
        try
        {
            var planner = new GameInstallPlanner(CoreClientFactory.CreateHoYoPlayClient());
            // The package API keys on the launcher's own game id, so the biz has to be resolved to it first.
            GameId? gameId = GameId.FromGameBiz(new GameBiz(game.Game.GameId));
            if (gameId is null)
            {
                PlanText.Text = $"{game.Game.GameId} 不在官方游戏清单里，无法查询更新。";
                return;
            }
            GameInstallPlan plan = await planner.GetPlanAsync(gameId, game.Directory);
            PlanText.Text = plan.Describe();
            Logger.Info($"install plan {game.Game.GameId}: {plan.Describe()}");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException or NotSupportedException)
        {
            PlanText.Text = "查询失败：" + ex.Message;
        }
        finally
        {
            PlanButton.IsEnabled = true;
        }
    }


    private void UpdateDebugShellHint()
    {
        var game = SelectedGame;
        var runtime = SelectedRuntime;
        if (game is null || runtime is null)
        {
            DebugShellButton.IsEnabled = false;
            DebugShellHint.Text = "";
            return;
        }

        var terminal = DebugShell.Resolve();
        DebugShellButton.IsEnabled = terminal is not null;
        try
        {
            DebugShellHint.Text = terminal is null
                ? "没有找到终端模拟器（konsole/gnome-terminal/xterm…），调试终端不可用。"
                : DebugShell.Describe(terminal, BuildPlan(game, runtime));
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or ArgumentException or DirectoryNotFoundException)
        {
            DebugShellHint.Text = $"调试命令无法生成：{ex.Message}";
        }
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

    private ProtonLaunchPlan BuildPlan(GameInstallation game, ProtonRuntime runtime)
    {
        // The session validates the directories, so create them first: previewing the debug shell
        // command must not depend on the game having been launched once.
        Directory.CreateDirectory(PrefixRoot(game));
        Directory.CreateDirectory(ClientRoot());

        return new ProtonSession().Build(new ProtonLaunchRequest(
            runtime,
            PrefixRoot(game),
            ClientRoot(),
            game.Directory,
            game.ExecutablePath,
            EnableMangoHud: HudSwitch.IsOn));
    }

    private string PrefixRoot(GameInstallation game) => Path.Combine(_paths.PrefixesDirectory, game.Game.GameId);

    /// <summary>Proton only needs this directory to exist; it is not a real Steam installation.</summary>
    private string ClientRoot() => Directory.CreateDirectory(Path.Combine(_paths.DataDirectory, "steamclient")).FullName;

    private async Task<string> LaunchAsync(GameInstallation game, ProtonRuntime runtime)
    {
        var prefixRoot = Directory.CreateDirectory(PrefixRoot(game)).FullName;
        ClientRoot();

        if (await new ProcessWatcher(pollInterval: TimeSpan.FromMilliseconds(500)).IsRunningAsync(Path.Combine(prefixRoot, "pfx")))
        {
            return "这个 prefix 里已经有进程在跑，先关掉再启动。";
        }

        var plan = BuildPlan(game, runtime);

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

        if (!started)
        {
            return "proton 已拉起，但 90 秒内没看到游戏进程。日志在 " + Path.Combine(prefixRoot, "logs");
        }

        _ = TrackPlaySessionAsync(new GameBiz(game.Game.GameId), plan.WinePrefix, DateTimeOffset.Now);

        var spawned = StartExtraPrograms(ExtraProgramTiming.AfterGameStart, plan);
        return $"{game.Game.DisplayName} 已启动。prefix：{plan.WinePrefix}，日志：{Path.Combine(prefixRoot, "logs")}"
            + (spawned.Count == 0 ? "" : $"，附加程序：{string.Join("、", spawned)}");
    }

    /// <summary>
    /// Wait for the game to exit and save the session.
    /// </summary>
    /// <remarks>
    /// The session length comes from the process watch, not from the launcher's own process: proton
    /// hands off and exits, so the launcher has nothing to wait on. Recording happens after the
    /// prefix goes quiet, which also covers the case where the game restarts itself once.
    /// </remarks>
    private static async Task TrackPlaySessionAsync(GameBiz biz, string winePrefix, DateTimeOffset startedAt)
    {
        try
        {
            var watcher = new ProcessWatcher(pollInterval: TimeSpan.FromSeconds(2));
            bool quiet = await watcher.WaitForQuietAsync(winePrefix, TimeSpan.FromSeconds(120));
            if (!quiet)
            {
                Logger.Warn($"play time not recorded for {biz.Value}: prefix never went quiet");
                return;
            }

            new PlayTimeService().Record(biz, 0, startedAt, DateTimeOffset.Now);
        }
        catch (Exception ex)
        {
            // Time tracking must never surface as a launch failure.
            Logger.Error(ex, "play time recording failed");
        }
    }

    private List<string> StartExtraPrograms(ExtraProgramTiming timing, ProtonLaunchPlan plan)
    {
        var started = new List<string>();
        foreach (var program in _extras.Where(x => x.Enabled && x.Timing == timing))
        {
            var process = StartExtraProgram(program, plan);
            if (process is null)
            {
                continue;
            }

            started.Add(program.Name.Length == 0 ? Path.GetFileName(program.Path) : program.Name);
        }
        return started;
    }

    /// <summary>
    /// Spawns one extra program with the game's prefix environment. Failures return null: a helper
    /// program must never take the game down with it.
    /// </summary>
    private System.Diagnostics.Process? StartExtraProgram(ExtraProgram program, ProtonLaunchPlan plan)
    {
        try
        {
            var info = new System.Diagnostics.ProcessStartInfo(program.Path)
            {
                WorkingDirectory = plan.WorkingDirectory,
                UseShellExecute = false,
            };
            foreach (var argument in program.Arguments)
            {
                info.ArgumentList.Add(argument);
            }
            foreach (var pair in plan.Environment)
            {
                info.Environment[pair.Key] = pair.Value;
            }
            foreach (var name in plan.EnvironmentToUnset)
            {
                info.Environment.Remove(name);
            }

            return System.Diagnostics.Process.Start(info);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            StatusText.Text = $"附加程序 {program.Name} 启动失败：{ex.Message}";
            return null;
        }
    }

    // ------------------------------------------------------- extra programs

    private void OnAddExtraProgram(object sender, RoutedEventArgs e)
    {
        var path = ExtraPathBox.Text.Trim();
        if (path.Length == 0)
        {
            StatusText.Text = "先填可执行文件路径。";
            return;
        }

        var program = new ExtraProgram
        {
            Name = ExtraNameBox.Text.Trim(),
            Path = path,
            Timing = ExtraTimingBox.SelectedIndex == 1 ? ExtraProgramTiming.AfterGameStart : ExtraProgramTiming.Manual,
        };

        _extras = [.. _extras, program];
        _extraStore.Save(_extras);
        ExtraNameBox.Text = "";
        ExtraPathBox.Text = "";
        LoadExtras();
    }

    private void OnRemoveExtraProgram(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not string path)
        {
            return;
        }

        _extras = _extras.Where(x => x.Path != path).ToArray();
        _extraStore.Save(_extras);
        LoadExtras();
    }

    private void OnRunExtraProgram(object sender, RoutedEventArgs e)
    {
        var game = SelectedGame;
        var runtime = SelectedRuntime;
        if (game is null || runtime is null)
        {
            return;
        }

        if ((sender as FrameworkElement)?.Tag is not string path)
        {
            return;
        }

        var program = _extras.FirstOrDefault(x => x.Path == path);
        if (program is null)
        {
            return;
        }

        var process = StartExtraProgram(program, BuildPlan(game, runtime));
        StatusText.Text = process is null
            ? $"附加程序 {(program.Name.Length == 0 ? path : program.Name)} 没能启动。"
            : $"已启动 {program.Name}（pid {process.Id}），环境与游戏一致。";
    }

    private void OnDebugShellClick(object sender, RoutedEventArgs e)
    {
        var game = SelectedGame;
        var runtime = SelectedRuntime;
        if (game is null || runtime is null)
        {
            return;
        }

        var terminal = DebugShell.Resolve();
        if (terminal is null)
        {
            return;
        }

        var plan = BuildPlan(game, runtime);
        try
        {
            var info = new System.Diagnostics.ProcessStartInfo(terminal.Executable)
            {
                WorkingDirectory = plan.WorkingDirectory,
                UseShellExecute = false,
            };
            foreach (var argument in DebugShell.BuildArguments(terminal, plan))
            {
                info.ArgumentList.Add(argument);
            }
            var process = System.Diagnostics.Process.Start(info);
            StatusText.Text = process is null ? "终端没能打开。" : $"调试终端已打开（pid {process.Id}）。";
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            StatusText.Text = $"终端启动失败：{ex.Message}";
        }
    }

    private sealed class ExtraRow
    {
        public string Title { get; init; } = "";

        public string Subtitle { get; init; } = "";

        public string Path { get; init; } = "";

        public Visibility ManualVisibility { get; init; }
    }

    private sealed class GameRow
    {
        public string Title { get; init; } = "";

        public string Subtitle { get; init; } = "";

        public string Channel { get; init; } = "";
    }

    /// <summary>
    /// Total and today's play time for the selected game. The day boundary comes from the settings
    /// page so the number here agrees with miHoYo's own 04:00 reset instead of splitting at midnight.
    /// </summary>
    private void ShowPlayTime()
    {
        try
        {
            var selected = SelectedGame;
            if (selected is null)
            {
                PlayTimeText.Text = string.Empty;
                return;
            }

            var biz = new GameBiz(selected.Game.GameId);
            var service = new PlayTimeService { DayStartHour = new Starward.Linux.Settings.AppSettings().PlayTimeDayStartHour };
            var total = service.Totals().FirstOrDefault(x => x.Biz == biz);
            var today = service.DailyTotals(biz, days: 1).LastOrDefault();

            string totalText = total is null || total.Total == TimeSpan.Zero
                ? "还没有记录"
                : $"{Format(total.Total)}（{total.Sessions} 次）";
            PlayTimeText.Text = $"游玩时长：{totalText} · 今日 {Format(today.Total)}";
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The database may be unavailable; a missing summary must not break the launcher.
            Logger.Warn($"play time summary failed: {ex.Message}");
            PlayTimeText.Text = string.Empty;
        }
    }

    private static string Format(TimeSpan span)
        => span.TotalHours >= 1 ? $"{(int)span.TotalHours} 小时 {span.Minutes} 分" : $"{span.Minutes} 分";
}
