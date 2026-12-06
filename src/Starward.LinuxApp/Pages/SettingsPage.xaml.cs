using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Starward.Linux;
using Starward.Linux.Background;
using Starward.Linux.Gamepad;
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
        LoadGamepad();
        App.TrayAvailabilityChanged += OnTrayAvailabilityChanged;
        Unloaded += (_, _) =>
        {
            App.TrayAvailabilityChanged -= OnTrayAvailabilityChanged;
            _gamepad.Stop();
        };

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
    private readonly GamepadHost _gamepad = new();
    private GamepadSettings _gamepadSettings = GamepadSettings.Default;

    /// <summary>
    /// Shows the stored chords and starts the reader when the feature is on. Enumeration happens here rather
    /// than at startup so a missing gamepad reads as a hint instead of a failure.
    /// </summary>
    private void LoadGamepad()
    {
        try
        {
            _gamepadSettings = GamepadSettings.Load();
        }
        catch (Exception ex) when (ex is InvalidOperationException or Microsoft.Data.Sqlite.SqliteException)
        {
            GamepadStatusText.Text = "读不到设置（数据库未就绪），保持默认值。";
            return;
        }

        GamepadEnabledBox.IsChecked = _gamepadSettings.Enabled;
        GamepadGuideBox.Text = _gamepadSettings.GuideChord;
        GamepadShareBox.Text = _gamepadSettings.ShareChord;

        var devices = InputDevices.Gamepads();
        if (devices.Count == 0)
        {
            GamepadDeviceText.Text = "没有检测到手柄。";
            return;
        }
        GamepadDeviceText.Text = "检测到：" + string.Join("、", devices.Select(x => x.Name));
        if (!_gamepadSettings.Enabled)
        {
            GamepadStatusText.Text = "已关闭，勾上左边就生效。";
            return;
        }
        StartGamepad(devices[0]);
    }


    private void StartGamepad(InputDevice device)
    {
        try
        {
            using VirtualKeyboard keyboard = VirtualKeyboard.Open();
            keyboard.Create("Starward virtual keyboard", _gamepadSettings.ToMapping().AllKeys);
            // The device has to outlive the tap, so the keyboard is handed to the host rather than disposed here.
            var sink = new PersistentKeyboard(keyboard);
            if (_gamepad.Start(device, _gamepadSettings.ToMapping(), sink))
            {
                GamepadStatusText.Text = $"已接管：{device.Name}（Guide {_gamepadSettings.GuideChord} / Share {_gamepadSettings.ShareChord}）";
                Logger.Info($"gamepad reader started on {device.EventNode} ({device.Name}), guide={_gamepadSettings.GuideChord} share={_gamepadSettings.ShareChord}");
            }
            else
            {
                sink.Dispose();
                GamepadStatusText.Text = "按键映射是空的，什么都没发。";
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            GamepadStatusText.Text = "用不了 uinput：" + ex.Message;
        }
    }


    private void OnGamepadEnabledClick(object sender, RoutedEventArgs e)
    {
        _gamepadSettings = _gamepadSettings with { Enabled = GamepadEnabledBox.IsChecked == true };
        SaveGamepad();
    }


    private void OnGamepadSaveClick(object sender, RoutedEventArgs e)
    {
        _gamepadSettings = _gamepadSettings with
        {
            GuideChord = GamepadGuideBox.Text.Trim(),
            ShareChord = GamepadShareBox.Text.Trim(),
        };
        SaveGamepad();
    }


    private void SaveGamepad()
    {
        string? problem = _gamepadSettings.Validate();
        if (problem is not null)
        {
            GamepadStatusText.Text = problem;
            return;
        }
        try
        {
            _gamepadSettings.Save();
        }
        catch (Exception ex) when (ex is InvalidOperationException or Microsoft.Data.Sqlite.SqliteException)
        {
            GamepadStatusText.Text = "保存失败（数据库未就绪）：" + ex.Message;
            return;
        }
        _gamepad.Stop();
        if (_gamepadSettings.Enabled)
        {
            var device = InputDevices.Gamepads().FirstOrDefault();
            if (device is null)
            {
                GamepadDeviceText.Text = "没有检测到手柄。";
                return;
            }
            StartGamepad(device);
        }
        else
        {
            GamepadStatusText.Text = "已关闭。";
        }
    }


    /// <summary>Keeps the uinput keyboard alive for as long as the reader uses it.</summary>
    private sealed class PersistentKeyboard(VirtualKeyboard keyboard) : IKeyboardSink, IDisposable
    {
        public void Tap(IReadOnlyList<ushort> keys) => keyboard.Tap(keys);

        public void Dispose() => keyboard.Dispose();
    }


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

        AutostartRegistration registration = Autostart;
        AutostartCheck.IsChecked = registration.IsEnabled;
        AutostartHint.Text = registration.IsEnabled
            ? $"已写入 {registration.FilePath}；登录时以托盘方式启动。"
            : "未设置自动启动。";

        TrayHint.Text = App.TrayRegistered
            ? "托盘项已注册，最小化后可从托盘回到窗口。"
            : "当前桌面没有可用的托盘（StatusNotifierWatcher），“最小化到托盘”不可选，关闭窗口即退出。";

        _loadingSettings = false;
    }

    private static AutostartRegistration Autostart => new(Paths.ConfigHome);


    private static string? ExecutablePath()
    {
        // Under `dotnet Starward.LinuxApp.dll` ProcessPath is the muxer; the apphost is what a session
        // manager must start, so prefer the assembly's own launcher when the host is the muxer.
        string? path = Environment.ProcessPath;
        if (path is null)
        {
            return null;
        }
        return Path.GetFileNameWithoutExtension(path) is "dotnet" ? null : path;
    }


    private void OnAutostartClick(object sender, RoutedEventArgs e)
    {
        try
        {
            AutostartRegistration registration = Autostart;
            if (AutostartCheck.IsChecked == true)
            {
                string? executable = ExecutablePath();
                if (executable is null)
                {
                    AutostartCheck.IsChecked = false;
                    AutostartHint.Text = "当前是以 dotnet 宿主启动的，无法写入自启项；请用发布后的可执行文件启动。";
                    return;
                }
                registration.Enable(executable);
            }
            else
            {
                registration.Disable();
            }
            AutostartHint.Text = registration.IsEnabled
                ? $"已写入 {registration.FilePath}；登录时以托盘方式启动。"
                : "未设置自动启动。";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            AutostartCheck.IsChecked = Autostart.IsEnabled;
            AutostartHint.Text = $"写入自启项失败：{ex.Message}";
        }
    }


    /// <summary>Probe: flip the autostart entry so a headless run can prove the file lands where the session reads it.</summary>
    public void ProbeAutostart(bool enable)
    {
        AutostartCheck.IsChecked = enable;
        OnAutostartClick(AutostartCheck, new RoutedEventArgs());
        // Bring the row into view so a headless capture shows the state that was just written.
        AutostartCheck.StartBringIntoView();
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
