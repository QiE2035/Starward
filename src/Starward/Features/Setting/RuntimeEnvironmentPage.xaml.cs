using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Starward.Helpers;
using Starward.Linux.Platform;
using Starward.Linux.Runtime;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

namespace Starward.Features.Setting;

/// <summary>
/// 负责：展示「运行环境」页的运行时、组件、自定义 runner、prefix、默认运行时与诊断，并确认执行维护操作。
/// 不负责：直接下载或删文件；安装、删除与文件操作都在 <see cref="RuntimeEnvironmentService"/>。
/// 何时更新：运行环境页增加新的维护动作或启动选项时。
/// </summary>
public sealed partial class RuntimeEnvironmentPage : PageBase
{
    private readonly ILogger<RuntimeEnvironmentPage> _logger = AppConfig.GetLogger<RuntimeEnvironmentPage>();
    private readonly RuntimeEnvironmentService _service = new(LinuxStartup.Paths.PrefixesDirectory);
    private readonly List<DefaultRuntimeOption> _defaultOptions = [];
    private bool _updating;
    private bool _enableMangoHud;
    private bool _enableProtonLog;
    private IReadOnlyList<RuntimeRow> _runtimes = [];
    private IReadOnlyList<PrefixRow> _prefixes = [];
    private IReadOnlyList<string> _diagnostics = [];
    private IReadOnlyList<ComponentVersionRow> _dxvkVersions = [];
    private IReadOnlyList<ComponentVersionRow> _vkd3dVersions = [];
    private bool _mangoHudAvailable;
    private bool _showComponentSources;
    private bool _canInstall = true;
    private string _dxvkActiveText = string.Empty;
    private string _vkd3dActiveText = string.Empty;
    private string? _statusMessage;


    public RuntimeEnvironmentPage()
    {
        this.InitializeComponent();
    }


    public IReadOnlyList<RuntimeRow> Runtimes
    {
        get => _runtimes;
        set => SetProperty(ref _runtimes, value);
    }

    public IReadOnlyList<PrefixRow> Prefixes
    {
        get => _prefixes;
        set => SetProperty(ref _prefixes, value);
    }

    public IReadOnlyList<string> Diagnostics
    {
        get => _diagnostics;
        set => SetProperty(ref _diagnostics, value);
    }

    public IReadOnlyList<ComponentVersionRow> DxvkVersions
    {
        get => _dxvkVersions;
        set => SetProperty(ref _dxvkVersions, value);
    }

    public IReadOnlyList<ComponentVersionRow> Vkd3dVersions
    {
        get => _vkd3dVersions;
        set => SetProperty(ref _vkd3dVersions, value);
    }

    public bool ShowComponentSources
    {
        get => _showComponentSources;
        set => SetProperty(ref _showComponentSources, value);
    }

    public bool CanInstall
    {
        get => _canInstall;
        set => SetProperty(ref _canInstall, value);
    }

    public string DxvkActiveText
    {
        get => _dxvkActiveText;
        set => SetProperty(ref _dxvkActiveText, value);
    }

    public string Vkd3dActiveText
    {
        get => _vkd3dActiveText;
        set => SetProperty(ref _vkd3dActiveText, value);
    }

    public bool MangoHudAvailable
    {
        get => _mangoHudAvailable;
        set => SetProperty(ref _mangoHudAvailable, value);
    }

    public bool EnableMangoHud
    {
        get => _enableMangoHud;
        set
        {
            if (SetProperty(ref _enableMangoHud, value) && !_updating)
            {
                _service.SetEnableMangoHud(value);
            }
        }
    }

    public bool EnableProtonLog
    {
        get => _enableProtonLog;
        set
        {
            if (SetProperty(ref _enableProtonLog, value) && !_updating)
            {
                _service.SetEnableProtonLog(value);
            }
        }
    }

    public string? StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }


    protected override void OnLoaded()
    {
        Refresh();
    }


    private void Refresh()
    {
        try
        {
            var snapshot = _service.Read();
            Runtimes = snapshot.Runtimes;
            Prefixes = snapshot.Prefixes;
            Diagnostics = snapshot.Diagnostics;
            MangoHudAvailable = snapshot.MangoHudAvailable;
            ShowComponentSources = snapshot.ShowComponentSources;
            DxvkVersions = snapshot.DxvkVersions;
            Vkd3dVersions = snapshot.Vkd3dVersions;
            DxvkActiveText = snapshot.DxvkActiveText;
            Vkd3dActiveText = snapshot.Vkd3dActiveText;

            _updating = true;
            TextBox_ProtonSource.Text = snapshot.ProtonSource;
            TextBox_DxvkSource.Text = snapshot.DxvkSource;
            TextBox_Vkd3dSource.Text = snapshot.Vkd3dSource;
            EnableMangoHud = snapshot.EnableMangoHud;
            EnableProtonLog = snapshot.EnableProtonLog;
            _defaultOptions.Clear();
            _defaultOptions.AddRange(snapshot.Options);
            ComboBox_DefaultRuntime.ItemsSource = _defaultOptions;
            ComboBox_DefaultRuntime.SelectedItem =
                _defaultOptions.Find(x => x.Id == snapshot.SelectedDefaultOptionId) ?? _defaultOptions[0];
            _updating = false;
        }
        catch (Exception ex)
        {
            _updating = false;
            _logger.LogError(ex, "Read runtime environment");
            StatusMessage = ex.Message;
        }
    }


    private void Button_Refresh_Click(object sender, RoutedEventArgs e)
    {
        StatusMessage = null;
        Refresh();
    }


    private void ComboBox_DefaultRuntime_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updating || ComboBox_DefaultRuntime.SelectedItem is not DefaultRuntimeOption option)
        {
            return;
        }
        _service.SetDefaultRuntime(option.Id);
        Refresh();
    }


    private void Button_SetDefault_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string runtimeId })
        {
            _service.SetDefaultRuntime(runtimeId);
            Refresh();
        }
    }


    private void Button_CopyCommand_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (sender is Button { Tag: string runtimeId })
            {
                string command = _service.BuildDiagnosticCommand(runtimeId);
                if (!string.IsNullOrWhiteSpace(command))
                {
                    ClipboardHelper.SetText(command);
                    StatusMessage = Lang.RuntimeEnvironmentPage_Copied;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Copy runtime diagnostic command");
            StatusMessage = ex.Message;
        }
    }

    private async void Button_RemoveRuntime_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string runtimeId })
        {
            return;
        }
        try
        {
            string name = Runtimes.FirstOrDefault(x => x.Id == runtimeId)?.DisplayName ?? runtimeId;
            var dialog = new ContentDialog
            {
                Title = Lang.RuntimeEnvironmentPage_RemoveRuntime,
                Content = string.Format(CultureInfo.CurrentCulture, Lang.RuntimeEnvironmentPage_RemoveRuntimeConfirm, name),
                PrimaryButtonText = Lang.Common_Remove,
                SecondaryButtonText = Lang.Common_Cancel,
                DefaultButton = ContentDialogButton.Secondary,
                XamlRoot = this.XamlRoot,
            };
            if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            {
                return;
            }
            var result = _service.RemoveRuntime(runtimeId);
            Refresh();
            StatusMessage = result.Message;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Remove runtime {RuntimeId}", runtimeId);
            StatusMessage = ex.Message;
        }
    }

    private void Button_SaveSources_Click(object sender, RoutedEventArgs e)
    {
        bool ok = _service.SetProtonSource(TextBox_ProtonSource.Text);
        if (ShowComponentSources)
        {
            ok &= _service.SetComponentSource(ComponentKind.Dxvk, TextBox_DxvkSource.Text);
            ok &= _service.SetComponentSource(ComponentKind.Vkd3d, TextBox_Vkd3dSource.Text);
        }
        Refresh();
        StatusMessage = ok ? Lang.Common_Success : "来源需要 owner/repo 格式。";
    }

    private async void Button_InstallProton_Click(object sender, RoutedEventArgs e) =>
        await RunInstallAsync(progress => _service.InstallProtonAsync(progress));

    private async void Button_InstallDxvk_Click(object sender, RoutedEventArgs e) =>
        await RunInstallAsync(progress => _service.InstallComponentAsync(ComponentKind.Dxvk, progress));

    private async void Button_InstallVkd3d_Click(object sender, RoutedEventArgs e) =>
        await RunInstallAsync(progress => _service.InstallComponentAsync(ComponentKind.Vkd3d, progress));

    private async Task RunInstallAsync(Func<IProgress<string>, Task<ComponentOperationResult>> install)
    {
        if (!CanInstall)
        {
            return;
        }
        CanInstall = false;
        StatusMessage = Lang.RuntimeEnvironmentPage_Installing;
        try
        {
            var progress = new Progress<string>(text => StatusMessage = text);
            var result = await install(progress);
            Refresh();
            StatusMessage = result.Message;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Install runtime component");
            StatusMessage = ex.Message;
        }
        finally
        {
            CanInstall = true;
        }
    }

    private void Button_ActivateComponent_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tag } && TryParseComponentTag(tag, out var kind, out var version))
        {
            var result = _service.SetComponentActive(kind, version);
            Refresh();
            StatusMessage = result.Message;
        }
    }

    private async void Button_RemoveComponent_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tag } || !TryParseComponentTag(tag, out var kind, out var version))
        {
            return;
        }
        try
        {
            var dialog = new ContentDialog
            {
                Title = Lang.Common_Remove,
                Content = string.Format(CultureInfo.CurrentCulture, Lang.RuntimeEnvironmentPage_RemoveComponentConfirm, version),
                PrimaryButtonText = Lang.Common_Remove,
                SecondaryButtonText = Lang.Common_Cancel,
                DefaultButton = ContentDialogButton.Secondary,
                XamlRoot = this.XamlRoot,
            };
            if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            {
                return;
            }
            var result = _service.RemoveComponent(kind, version);
            Refresh();
            StatusMessage = result.Message;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Remove component {Kind} {Version}", kind, version);
            StatusMessage = ex.Message;
        }
    }

    private void Button_AddCustomRunner_Click(object sender, RoutedEventArgs e)
    {
        var result = _service.AddCustomRunner(
            TextBox_CustomRunnerName.Text,
            TextBox_CustomRunnerExecutable.Text,
            TextBox_CustomRunnerArguments.Text);
        if (result.Success)
        {
            TextBox_CustomRunnerName.Text = string.Empty;
            TextBox_CustomRunnerExecutable.Text = string.Empty;
            TextBox_CustomRunnerArguments.Text = string.Empty;
        }
        Refresh();
        StatusMessage = result.Message;
    }

    private static bool TryParseComponentTag(string? tag, out ComponentKind kind, out string version)
    {
        kind = ComponentKind.Dxvk;
        version = string.Empty;
        if (string.IsNullOrEmpty(tag))
        {
            return false;
        }
        int separator = tag.IndexOf('|');
        if (separator <= 0 || separator >= tag.Length - 1)
        {
            return false;
        }
        string name = tag[..separator];
        version = tag[(separator + 1)..];
        if (name == "Dxvk")
        {
            kind = ComponentKind.Dxvk;
            return true;
        }
        if (name == "Vkd3d")
        {
            kind = ComponentKind.Vkd3d;
            return true;
        }
        return false;
    }


    private async void Button_Rebuild_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string directory })
        {
            await RunMaintenanceAsync(directory, clean: false);
        }
    }


    private async void Button_Clean_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string directory })
        {
            await RunMaintenanceAsync(directory, clean: true);
        }
    }


    private async Task RunMaintenanceAsync(string directory, bool clean)
    {
        try
        {
            string title = clean
                ? Lang.RuntimeEnvironmentPage_CleanConfirmTitle
                : Lang.RuntimeEnvironmentPage_RebuildConfirmTitle;
            string format = clean
                ? Lang.RuntimeEnvironmentPage_CleanConfirmContent
                : Lang.RuntimeEnvironmentPage_RebuildConfirmContent;
            var dialog = new ContentDialog
            {
                Title = title,
                Content = string.Format(CultureInfo.CurrentCulture, format, directory),
                PrimaryButtonText = clean ? Lang.Common_Delete : Lang.Common_Confirm,
                SecondaryButtonText = Lang.Common_Cancel,
                DefaultButton = ContentDialogButton.Secondary,
                XamlRoot = this.XamlRoot,
            };
            if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            {
                return;
            }

            var result = clean ? _service.CleanPrefix(directory) : _service.RebuildPrefix(directory);
            Refresh();
            StatusMessage = result.Message;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Maintain prefix {Directory}", directory);
            StatusMessage = ex.Message;
        }
    }
}
