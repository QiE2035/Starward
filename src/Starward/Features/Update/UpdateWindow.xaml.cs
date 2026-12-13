using Microsoft.Extensions.Logging;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Starward.Features.Setting;
using Starward.Language;
using Starward.Setup.Core;
using System;
using System.Threading.Tasks;
using Windows.Graphics;
using Windows.System;
using CommunityToolkit.Mvvm.Messaging;

namespace Starward.Features.Update;

/// <summary>
/// 「有新版本」提示窗：只说明当前版本、AUR 上的版本，以及用 <c>pacman -Syu</c> 升级。
/// </summary>
/// <remarks>
/// 负责：把更新结论显示出来，并提供 AUR 包页面的入口。
/// 不负责：下载、安装、重启 —— Linux 版由系统包管理器更新（<c>requirements.md</c> R4.10），本窗口没有任何下载入口，
///         也不请求 GitHub。更新说明的拉取（原 WebView2 通道）随 Windows 更新通道一起删除。
/// 何时更新：上游恢复「窗口内展示更新说明」的能力、且发行方式不再是 AUR 包时。
/// </remarks>
public sealed partial class UpdateWindow : WindowBase
{
    /// <summary>AUR 上 Starward 相关包的搜索页，用户可以自己挑 <c>starward-bin</c> / <c>starward-git</c>。</summary>
    private const string AurSearchUrl = "https://aur.archlinux.org/packages?K=starward";


    private readonly ILogger<UpdateWindow> _logger = AppConfig.GetLogger<UpdateWindow>();


    public UpdateWindow()
    {
        this.InitializeComponent();
        InitializeWindow();
        WeakReferenceMessenger.Default.Register<LanguageChangedMessage>(this, (_, _) => this.Bindings.Update());
    }


    private void InitializeWindow()
    {
        AppWindow.TitleBar.ExtendsContentIntoTitleBar = true;
        Title = "Starward · Update";
        RootGrid.RequestedTheme = ShouldAppsUseDarkMode() ? ElementTheme.Dark : ElementTheme.Light;
        SystemBackdrop = new DesktopAcrylicBackdrop();
        AdaptTitleBarButtonColorToActuallTheme();
        SetIcon();
    }


    /// <summary>
    /// 调用方（上游 <c>MainView</c>）用对象初始化器传入它拿到的发行信息。Linux 版不会再有可下载的发行物，
    /// 所以运行时恒为 null；保留它是为了让调用方继续编译，并在有人真传了版本时显示出来。
    /// </summary>
    public ReleaseInfoDetail? NewVersion { get; set; }


    /// <summary>一行版本摘要：当前版本，以及 AUR 上能看到的版本（如果调用方给了）。</summary>
    public string VersionSummary => NewVersion is null
        ? $"{AppConfig.AppVersion}"
        : $"{AppConfig.AppVersion} → {NewVersion.Version}";


    public new void Activate()
    {
        CenterInScreen();
        base.Activate();
    }


    private void CenterInScreen()
    {
        RectInt32 workArea = DisplayArea.GetFromWindowId(MainWindowId, DisplayAreaFallback.Nearest).WorkArea;
        int w = (int)Math.Min(560 * UIScale, workArea.Width * 0.9);
        int h = (int)Math.Min(360 * UIScale, workArea.Height * 0.9);
        int x = workArea.X + (workArea.Width - w) / 2;
        int y = workArea.Y + (workArea.Height - h) / 2;
        AppWindow.MoveAndResize(new RectInt32(x, y, w, h));
    }


    private void RootGrid_Loaded(object sender, RoutedEventArgs e)
    {
        this.Bindings.Update();
    }


    private async void AurPage_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await Launcher.LaunchUriAsync(new Uri(AurSearchUrl));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Open AUR page");
        }
    }


    private void Close_Click(object sender, RoutedEventArgs e) => this.Close();
}
