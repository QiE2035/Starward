using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Starward.Helpers;
using Starward.Linux.Platform;
using Starward.Linux.Runtime;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;

namespace Starward.Features.Setting;

/// <summary>
/// 负责：展示「运行环境」页的运行时、prefix、默认运行时与诊断，并确认执行前缀维护操作。
/// 不负责：安装运行时/组件（M4），也不直接删文件；文件操作都在 <see cref="RuntimeEnvironmentService"/>。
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
    private bool _mangoHudAvailable;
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

            _updating = true;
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
