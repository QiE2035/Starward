using System;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Starward.Linux.Interop;
using Starward.Linux.Update;
using Tmds.DBus.Protocol;

namespace Starward.LinuxApp.Pages;

public sealed partial class SettingsPage : Page
{
    private readonly UpdateChecker _checker = new();
    private string? _packageUrl;

    public SettingsPage()
    {
        InitializeComponent();
        VersionText.Text = $"当前版本：{CurrentVersion}";
        UpdateText.Text = "尚未检查更新。";
        if (Environment.GetEnvironmentVariable("STARWARD_PROBE") == "settings")
        {
            // Probe mode: exercise the live AUR query so a headless capture shows a real result.
            Loaded += async (_, _) =>
            {
                await Task.Delay(1500);
                OnCheckUpdateClick(this, new RoutedEventArgs());
            };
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
}
