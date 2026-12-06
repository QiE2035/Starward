using System;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Starward.Linux;
using Starward.Linux.Background;
using Starward.Linux.Interop;
using Starward.Linux.Settings;
using Starward.Linux.Update;
using Tmds.DBus.Protocol;

namespace Starward.LinuxApp.Pages;

public sealed partial class SettingsPage : Page
{
    private readonly UpdateChecker _checker = new();

    private readonly AppSettings _settings = new();

    /// <summary>Set while the boxes are being populated so they do not write back what they read.</summary>
    private bool _loadingSettings;

    private static readonly LinuxPathService Paths = new();

    private static UrlSchemeRegistration Registration => new(Paths.DataHome, Paths.ConfigHome);
    private string? _packageUrl;

    public SettingsPage()
    {
        InitializeComponent();
        VersionText.Text = $"当前版本：{CurrentVersion}";
        SchemeText.Text = $"注册表：{Registration.DesktopFilePath}";
        UpdateText.Text = "尚未检查更新。";
        PathsText.Text = $"数据目录：{Paths.DataDirectory}\n日志目录：{Paths.LogDirectory}\n数据库：{Paths.DatabasePath}";

        LoadSettings();
        App.TrayAvailabilityChanged += OnTrayAvailabilityChanged;
        Unloaded += (_, _) => App.TrayAvailabilityChanged -= OnTrayAvailabilityChanged;

        if (Environment.GetEnvironmentVariable("STARWARD_PROBE") == "settings")
        {
            // Probe mode: exercise the live AUR query so a headless capture shows a real result.
            Loaded += async (_, _) =>
            {
                await Task.Delay(1500);
                OnCheckUpdateClick(this, new RoutedEventArgs());
                OnRegisterSchemeClick(this, new RoutedEventArgs());

                // The data/log section sits below the fold; a headless capture cannot scroll itself.
                await Task.Delay(2000);
                SettingsScroll.ChangeView(null, double.MaxValue, null);
            };
        }
    }

    private void OnOpenDataClick(object sender, RoutedEventArgs e) => OpenDirectory(Paths.DataDirectory);

    private void OnOpenLogClick(object sender, RoutedEventArgs e) => OpenDirectory(Paths.LogDirectory);

    private static async void OpenDirectory(string path)
    {
        Directory.CreateDirectory(path);
        // The portal hands the path to the file manager; a missing handler only loses the shortcut.
        try
        {
            using var connection = new DBusConnection(DBusAddress.Session);
            await connection.ConnectAsync();
            await OpenUriPortal.OpenAsync(connection, new Uri(path).AbsoluteUri);
        }
        catch (Exception ex) when (ex is InvalidOperationException or TimeoutException or OperationCanceledException or IOException)
        {
            Logger.Warn($"could not open {path}: {ex.Message}");
        }
    }

    private void OnBackupClick(object sender, RoutedEventArgs e)
    {
        BackupButton.IsEnabled = false;
        try
        {
            string file = Path.Combine(Paths.DataDirectory, $"StarwardDatabase-{DateTime.Now:yyyyMMdd-HHmmss}.db");
            Starward.Linux.Data.StarwardDatabase.BackupDatabase(file);
            BackupStatus.Text = $"已备份到 {file}（{new FileInfo(file).Length / 1024} KB）";
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or Microsoft.Data.Sqlite.SqliteException)
        {
            BackupStatus.Text = ex.Message;
        }
        finally
        {
            BackupButton.IsEnabled = true;
        }
    }


    /// <summary>Informational version without the build metadata suffix.</summary>
    public static string CurrentVersion
    {
        get
        {
            var assembly = typeof(SettingsPage).Assembly;
            var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            if (!string.IsNullOrWhiteSpace(informational))
            {
                int plus = informational.IndexOf('+');
                return plus > 0 ? informational[..plus] : informational;
            }

            var version = assembly.GetName().Version;
            // A locally built assembly carries 0.0.0.x (or 0.0.0.0); call that a development build.
            bool unset = version is null || (version.Major + version.Minor + version.Build + version.Revision) == 0;
            return unset ? "dev" : version!.ToString(3);
        }
    }

    private async void OnCheckUpdateClick(object sender, RoutedEventArgs e)
    {
        CheckUpdateButton.IsEnabled = false;
        UpdateText.Text = "正在查询 AUR…";
        try
        {
            var status = await _checker.CheckAsync(CurrentVersion);
            UpdateText.Text = status.Message;
            _packageUrl = status.PackageUrl;
            OpenPackageButton.IsEnabled = _packageUrl is not null;
        }
        finally
        {
            CheckUpdateButton.IsEnabled = true;
        }
    }

    private readonly BackgroundService _background = new();

    private void OnImportBackgroundClick(object sender, RoutedEventArgs e)
    {
        var path = BackgroundPathBox.Text.Trim();
        if (string.IsNullOrEmpty(path))
        {
            BackgroundStatusText.Text = "先填一张图片的路径。";
            return;
        }

        try
        {
            var imported = _background.Import(path);
            _background.Current = imported.Path;
            BackgroundStatusText.Text = $"已导入并设为背景：{imported.Name}";
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or UnauthorizedAccessException)
        {
            BackgroundStatusText.Text = ex.Message;
        }
    }

    private void OnClearBackgroundClick(object sender, RoutedEventArgs e)
    {
        _background.Current = null;
        BackgroundStatusText.Text = "背景已关闭，图片仍留在数据目录里。";
    }

    private void OnRegisterSchemeClick(object sender, RoutedEventArgs e)
    {
        try
        {
            string exe = Environment.ProcessPath ?? "starward";
            Registration.Install(exe);
            SchemeText.Text = $"已注册：{Registration.DesktopFilePath}（Exec={exe} %u）";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SchemeText.Text = $"注册失败：{ex.Message}";
        }
    }

    private void OnUnregisterSchemeClick(object sender, RoutedEventArgs e)
    {
        try
        {
            Registration.Uninstall();
            SchemeText.Text = $"已注销。注册表位置：{Registration.DesktopFilePath}";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SchemeText.Text = $"注销失败：{ex.Message}";
        }
    }

    private async void OnOpenPackageClick(object sender, RoutedEventArgs e)
    {
        if (_packageUrl is null)
        {
            return;
        }

        string url = _packageUrl;
        OpenPackageButton.IsEnabled = false;
        try
        {
            using var connection = new DBusConnection(DBusAddress.Session);
            await connection.ConnectAsync();
            uint response = await OpenUriPortal.OpenAsync(connection, url);
            if (response != OpenUriPortal.ResponseSuccess)
            {
                UpdateText.Text = $"没能在浏览器里打开，手动访问：{url}";
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or TimeoutException or OperationCanceledException or System.IO.IOException)
        {
            UpdateText.Text = $"portal 打不开浏览器（{ex.Message}），手动访问：{url}";
        }
        finally
        {
            OpenPackageButton.IsEnabled = true;
        }
    }

    private void LoadSettings()
    {
        _loadingSettings = true;

        for (int hour = 0; hour <= 23; hour++)
        {
            DayStartBox.Items.Add(hour == 0 ? "0 点（自然日）" : $"{hour} 点");
        }
        DayStartBox.SelectedIndex = _settings.PlayTimeDayStartHour;

        CloseWindowBox.Items.Add(new ComboBoxItem { Content = "退出程序" });
        // Without a tray the window could never be brought back, so the option is shown disabled
        // instead of silently turning the close button into a one-way hide.
        CloseWindowBox.Items.Add(new ComboBoxItem { Content = "最小化到托盘", IsEnabled = App.TrayRegistered });
        CloseWindowBox.SelectedIndex = _settings.CloseWindow == CloseWindowOption.MinimizeToTray && App.TrayRegistered ? 1 : 0;

        TrayHint.Text = App.TrayRegistered
            ? "托盘项已注册，最小化后可从托盘回到窗口。"
            : "当前桌面没有可用的托盘（StatusNotifierWatcher），“最小化到托盘”不可选，关闭窗口即退出。";

        _loadingSettings = false;
    }

    private void OnTrayAvailabilityChanged(object? sender, EventArgs e)
    {
        // The tray is registered off the UI thread and usually finishes after this page is built.
        DispatcherQueue.TryEnqueue(LoadSettings);
    }

    private void OnDayStartChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingSettings || DayStartBox.SelectedIndex < 0)
        {
            return;
        }

        try
        {
            _settings.PlayTimeDayStartHour = DayStartBox.SelectedIndex;
        }
        catch (Exception ex) when (ex is ArgumentOutOfRangeException or InvalidOperationException)
        {
            Logger.Warn($"saving the play day start failed: {ex.Message}");
        }
    }

    private void OnCloseWindowChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingSettings || CloseWindowBox.SelectedIndex < 0)
        {
            return;
        }

        var option = CloseWindowBox.SelectedIndex == 1 ? CloseWindowOption.MinimizeToTray : CloseWindowOption.Exit;
        if (option == CloseWindowOption.MinimizeToTray && !App.TrayRegistered)
        {
            // A stale click on a disabled item would otherwise persist an option that cannot work.
            return;
        }

        _settings.CloseWindow = option;
    }
}
