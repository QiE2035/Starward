using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Starward.Helpers;
using Starward.Linux.Platform;
using Starward.Linux.Runtime;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Starward.Features.Setting;

/// <summary>
/// 负责：展示「运行环境」页的当前方案摘要、运行时、组件、前缀、启动选项与高级诊断，并确认执行维护操作。
/// 不负责：直接下载或删文件；安装、删除与文件操作都在 <see cref="RuntimeEnvironmentService"/>。
/// 何时更新：运行环境页增加新的维护动作、安装流程或启动选项时。
/// </summary>
public sealed partial class RuntimeEnvironmentPage : PageBase
{
    private readonly ILogger<RuntimeEnvironmentPage> _logger = AppConfig.GetLogger<RuntimeEnvironmentPage>();
    private readonly RuntimeEnvironmentService _service = new(LinuxStartup.Paths.PrefixesDirectory);
    private readonly List<DefaultRuntimeOption> _defaultOptions = [];
    private bool _updating;
    private bool _isInstalling;
    private string _installStatus = string.Empty;
    private CancellationTokenSource? _installCts;
    private IReadOnlyList<RuntimeRow> _runtimes = [];
    private IReadOnlyList<PrefixRow> _prefixes = [];
    private IReadOnlyList<string> _diagnostics = [];
    private IReadOnlyList<ComponentVersionRow> _dxvkVersions = [];
    private IReadOnlyList<ComponentVersionRow> _vkd3dVersions = [];
    private bool _mangoHudAvailable;
    private bool _enableMangoHud;
    private bool _enableProtonLog;
    private bool _showNoRuntimes;
    private bool _showNoDxvk;
    private bool _showNoVkd3d;
    private bool _showNoPrefixes;
    private bool _hasDiagnosticsProblems;
    private string _defaultRuntimeSummary = string.Empty;
    private string _summaryDetails = string.Empty;
    private string _diagnosticsSummary = string.Empty;
    private string _componentsNoteText = string.Empty;
    private string _mangoHudHint = string.Empty;
    private string _dxvkActiveText = string.Empty;
    private string _vkd3dActiveText = string.Empty;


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

    public bool IsInstalling
    {
        get => _isInstalling;
        set
        {
            if (SetProperty(ref _isInstalling, value))
            {
                OnPropertyChanged(nameof(CanInstall));
                OnPropertyChanged(nameof(CanRefresh));
            }
        }
    }

    public bool CanInstall => !IsInstalling;

    public bool CanRefresh => !IsInstalling;

    public string InstallStatus
    {
        get => _installStatus;
        set => SetProperty(ref _installStatus, value);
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

    public bool ShowNoRuntimes
    {
        get => _showNoRuntimes;
        set => SetProperty(ref _showNoRuntimes, value);
    }

    public bool ShowNoDxvk
    {
        get => _showNoDxvk;
        set => SetProperty(ref _showNoDxvk, value);
    }

    public bool ShowNoVkd3d
    {
        get => _showNoVkd3d;
        set => SetProperty(ref _showNoVkd3d, value);
    }

    public bool ShowNoPrefixes
    {
        get => _showNoPrefixes;
        set => SetProperty(ref _showNoPrefixes, value);
    }

    public bool HasDiagnosticsProblems
    {
        get => _hasDiagnosticsProblems;
        set => SetProperty(ref _hasDiagnosticsProblems, value);
    }

    public string DefaultRuntimeSummary
    {
        get => _defaultRuntimeSummary;
        set => SetProperty(ref _defaultRuntimeSummary, value);
    }

    public string SummaryDetails
    {
        get => _summaryDetails;
        set => SetProperty(ref _summaryDetails, value);
    }

    public string DiagnosticsSummary
    {
        get => _diagnosticsSummary;
        set => SetProperty(ref _diagnosticsSummary, value);
    }

    public string ComponentsNoteText
    {
        get => _componentsNoteText;
        set => SetProperty(ref _componentsNoteText, value);
    }

    public string MangoHudHint
    {
        get => _mangoHudHint;
        set => SetProperty(ref _mangoHudHint, value);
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


    protected override void OnLoaded()
    {
        Refresh();
    }


    protected override void OnUnloaded()
    {
        _installCts?.Cancel();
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
            DxvkVersions = snapshot.DxvkVersions;
            Vkd3dVersions = snapshot.Vkd3dVersions;
            DxvkActiveText = snapshot.DxvkActiveText;
            Vkd3dActiveText = snapshot.Vkd3dActiveText;
            ShowNoRuntimes = snapshot.Runtimes.Count == 0;
            ShowNoDxvk = snapshot.DxvkVersions.Count == 0;
            ShowNoVkd3d = snapshot.Vkd3dVersions.Count == 0;
            ShowNoPrefixes = snapshot.Prefixes.Count == 0;
            HasDiagnosticsProblems = snapshot.HasDiagnosticsProblems;
            int problems = Diagnostics.Count(x => !string.IsNullOrWhiteSpace(x) && x != "未发现异常。");
            DiagnosticsSummary = HasDiagnosticsProblems
                ? string.Format(CultureInfo.CurrentCulture, Lang.RuntimeEnvironmentPage_DiagnosticsProblemsFormat, problems)
                : Lang.RuntimeEnvironmentPage_NoProblems;

            var effective = snapshot.Runtimes.FirstOrDefault(x => x.IsEffectiveDefault);
            if (effective is null)
            {
                DefaultRuntimeSummary = Lang.RuntimeEnvironmentPage_SummaryNoRuntime;
                SummaryDetails = string.Empty;
                ComponentsNoteText = Lang.RuntimeEnvironmentPage_ComponentsWineNote;
            }
            else
            {
                DefaultRuntimeSummary = effective.IsExplicitDefault
                    ? effective.DisplayName
                    : string.Format(CultureInfo.CurrentCulture, Lang.RuntimeEnvironmentPage_SummaryAutoFormat, effective.DisplayName);
                string format = effective.Kind == "Proton"
                    ? Lang.RuntimeEnvironmentPage_SummaryProtonDetailsFormat
                    : Lang.RuntimeEnvironmentPage_SummaryFallbackDetailsFormat;
                SummaryDetails = string.Format(CultureInfo.CurrentCulture, format, effective.Version, effective.Source);
                ComponentsNoteText = effective.Kind == "Proton"
                    ? Lang.RuntimeEnvironmentPage_ComponentsProtonNote
                    : Lang.RuntimeEnvironmentPage_ComponentsWineNote;
            }

            MangoHudHint = snapshot.MangoHudAvailable
                ? Lang.RuntimeEnvironmentPage_MangoHudAvailableHint
                : Lang.RuntimeEnvironmentPage_MangoHudUnavailableHint;

            _updating = true;
            TextBox_ProtonSource.Text = snapshot.ProtonSource;
            TextBox_DxvkSource.Text = snapshot.DxvkSource;
            TextBox_Vkd3dSource.Text = snapshot.Vkd3dSource;
            EnableMangoHud = snapshot.EnableMangoHud;
            EnableProtonLog = snapshot.EnableProtonLog;
            _defaultOptions.Clear();
            _defaultOptions.AddRange(snapshot.Options);
            ComboBox_DefaultRuntime.ItemsSource = null;
            ComboBox_DefaultRuntime.ItemsSource = _defaultOptions;
            ComboBox_DefaultRuntime.SelectedItem =
                _defaultOptions.Find(x => x.Id == snapshot.SelectedDefaultOptionId) ?? _defaultOptions.FirstOrDefault();
            _updating = false;
        }
        catch (Exception ex)
        {
            _updating = false;
            _logger.LogError(ex, "Read runtime environment");
            ShowInfo(ex.Message, InfoBarSeverity.Error);
        }
    }


    private void ShowInfo(string message, InfoBarSeverity severity)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            message = Lang.Common_Error;
        }
        PageInfoBar.Severity = severity;
        PageInfoBar.Message = message;
        PageInfoBar.IsOpen = true;
    }


    private void Button_Refresh_Click(object sender, RoutedEventArgs e)
    {
        PageInfoBar.IsOpen = false;
        Refresh();
    }


    private void Button_ViewDiagnostics_Click(object sender, RoutedEventArgs e)
    {
        Expander_Advanced.IsExpanded = true;
    }


    private void ComboBox_DefaultRuntime_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updating || ComboBox_DefaultRuntime.SelectedItem is not DefaultRuntimeOption option)
        {
            return;
        }
        try
        {
            bool ok = _service.SetDefaultRuntime(option.Id);
            Refresh();
            ShowInfo(ok ? Lang.RuntimeEnvironmentPage_DefaultRuntimeChanged : Lang.RuntimeEnvironmentPage_DefaultRuntimeFailed,
                ok ? InfoBarSeverity.Success : InfoBarSeverity.Error);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Set default runtime {RuntimeId}", option.Id);
            ShowInfo(ex.Message, InfoBarSeverity.Error);
            Refresh();
        }
    }


    private void MenuItem_CopyCommand_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string runtimeId })
        {
            try
            {
                string command = _service.BuildDiagnosticCommand(runtimeId);
                if (!string.IsNullOrWhiteSpace(command))
                {
                    ClipboardHelper.SetText(command);
                    ShowInfo(Lang.RuntimeEnvironmentPage_Copied, InfoBarSeverity.Success);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Copy runtime diagnostic command");
                ShowInfo(ex.Message, InfoBarSeverity.Error);
            }
        }
    }


    private async void MenuItem_RemoveRuntime_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string runtimeId })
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
            ShowInfo(result.Message, result.Success ? InfoBarSeverity.Success : InfoBarSeverity.Error);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Remove runtime {RuntimeId}", runtimeId);
            ShowInfo(ex.Message, InfoBarSeverity.Error);
        }
    }


    private async void Button_InstallProton_Click(object sender, RoutedEventArgs e)
    {
        await ConfirmAndInstallAsync("Proton", (progress, token) => _service.InstallProtonAsync(progress, token));
    }


    private async void Button_InstallDxvk_Click(object sender, RoutedEventArgs e)
    {
        await ConfirmAndInstallAsync("DXVK", (progress, token) => _service.InstallComponentAsync(ComponentKind.Dxvk, progress, token));
    }


    private async void Button_InstallVkd3d_Click(object sender, RoutedEventArgs e)
    {
        await ConfirmAndInstallAsync("VKD3D", (progress, token) => _service.InstallComponentAsync(ComponentKind.Vkd3d, progress, token));
    }


    private async Task ConfirmAndInstallAsync(string componentName, Func<IProgress<string>, CancellationToken, Task<ComponentOperationResult>> install)
    {
        try
        {
            var dialog = new ContentDialog
            {
                Title = string.Format(CultureInfo.CurrentCulture, Lang.RuntimeEnvironmentPage_InstallTitleFormat, componentName),
                Content = string.Format(CultureInfo.CurrentCulture, Lang.RuntimeEnvironmentPage_InstallConfirmFormat, componentName),
                PrimaryButtonText = Lang.RuntimeEnvironmentPage_Install,
                SecondaryButtonText = Lang.Common_Cancel,
                DefaultButton = ContentDialogButton.Primary,
                XamlRoot = this.XamlRoot,
            };
            if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            {
                return;
            }
            await RunInstallAsync(componentName, install);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Confirm install {ComponentName}", componentName);
            ShowInfo(ex.Message, InfoBarSeverity.Error);
        }
    }


    private async Task RunInstallAsync(string componentName, Func<IProgress<string>, CancellationToken, Task<ComponentOperationResult>> install)
    {
        if (IsInstalling)
        {
            return;
        }
        _installCts?.Dispose();
        _installCts = new CancellationTokenSource();
        IsInstalling = true;
        InstallStatus = string.Format(CultureInfo.CurrentCulture, Lang.RuntimeEnvironmentPage_InstallStatusFormat, componentName);
        try
        {
            var progress = new Progress<string>(text =>
            {
                if (IsInstalling && !string.IsNullOrWhiteSpace(text))
                {
                    InstallStatus = text;
                }
            });
            var result = await install(progress, _installCts.Token);
            Refresh();
            ShowInfo(result.Message, result.Success ? InfoBarSeverity.Success : InfoBarSeverity.Error);
        }
        catch (OperationCanceledException)
        {
            ShowInfo(Lang.RuntimeEnvironmentPage_InstallCancelled, InfoBarSeverity.Informational);
            Refresh();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Install runtime {ComponentName}", componentName);
            ShowInfo(string.Format(CultureInfo.CurrentCulture, Lang.RuntimeEnvironmentPage_InstallFailedFormat, ex.Message), InfoBarSeverity.Error);
        }
        finally
        {
            IsInstalling = false;
            InstallStatus = string.Empty;
            _installCts?.Dispose();
            _installCts = null;
        }
    }


    private void Button_CancelInstall_Click(object sender, RoutedEventArgs e)
    {
        if (IsInstalling)
        {
            InstallStatus = Lang.RuntimeEnvironmentPage_Canceling;
            _installCts?.Cancel();
        }
    }


    private void Button_ActivateComponent_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string tag } && TryParseComponentTag(tag, out var kind, out var version))
        {
            try
            {
                var result = _service.SetComponentActive(kind, version);
                Refresh();
                ShowInfo(result.Message, result.Success ? InfoBarSeverity.Success : InfoBarSeverity.Error);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Activate component {Kind} {Version}", kind, version);
                ShowInfo(ex.Message, InfoBarSeverity.Error);
            }
        }
    }


    private void Button_DeactivateComponent_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string tag } && TryParseComponentTag(tag, out var kind, out var version))
        {
            try
            {
                var result = _service.SetComponentActive(kind, null);
                Refresh();
                ShowInfo(result.Message, result.Success ? InfoBarSeverity.Success : InfoBarSeverity.Error);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Deactivate component {Kind} {Version}", kind, version);
                ShowInfo(ex.Message, InfoBarSeverity.Error);
            }
        }
    }


    private async void Button_RemoveComponent_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string tag } || !TryParseComponentTag(tag, out var kind, out var version))
        {
            return;
        }
        try
        {
            bool active = (kind == ComponentKind.Dxvk ? DxvkVersions : Vkd3dVersions)
                .Any(x => x.IsActive && x.Version == version);
            string format = active
                ? Lang.RuntimeEnvironmentPage_RemoveComponentActiveConfirm
                : Lang.RuntimeEnvironmentPage_RemoveComponentConfirm;
            var dialog = new ContentDialog
            {
                Title = Lang.Common_Remove,
                Content = string.Format(CultureInfo.CurrentCulture, format, version),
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
            ShowInfo(result.Message, result.Success ? InfoBarSeverity.Success : InfoBarSeverity.Error);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Remove component {Kind} {Version}", kind, version);
            ShowInfo(ex.Message, InfoBarSeverity.Error);
        }
    }


    private async void Button_AddCustomRunner_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var nameBox = new TextBox
            {
                Header = Lang.RuntimeEnvironmentPage_CustomRunnerName,
                PlaceholderText = Lang.RuntimeEnvironmentPage_CustomRunnerName,
            };
            var exeBox = new TextBox
            {
                Header = Lang.RuntimeEnvironmentPage_CustomRunnerExecutable,
                PlaceholderText = Lang.RuntimeEnvironmentPage_CustomRunnerExecutable,
            };
            var browseButton = new Button
            {
                Content = Lang.RuntimeEnvironmentPage_CustomRunnerBrowse,
                VerticalAlignment = VerticalAlignment.Bottom,
            };
            browseButton.Click += async (_, _) =>
            {
                try
                {
                    string? file = await FileDialogHelper.PickSingleFileAsync(this.XamlRoot, ("可执行文件", "*"));
                    if (!string.IsNullOrWhiteSpace(file))
                    {
                        exeBox.Text = file;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Pick custom runner executable");
                }
            };
            var executablePanel = new Grid { ColumnSpacing = 8 };
            executablePanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            executablePanel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            executablePanel.Children.Add(exeBox);
            Grid.SetColumn(browseButton, 1);
            executablePanel.Children.Add(browseButton);

            var argsBox = new TextBox
            {
                Header = Lang.RuntimeEnvironmentPage_CustomRunnerArguments,
                PlaceholderText = Lang.RuntimeEnvironmentPage_CustomRunnerArguments,
            };
            var errorText = new TextBlock
            {
                Foreground = Application.Current.Resources["SystemFillColorCriticalBrush"] as Brush,
                TextWrapping = TextWrapping.Wrap,
                Visibility = Visibility.Collapsed,
            };
            var panel = new StackPanel { Spacing = 12, MinWidth = 360 };
            panel.Children.Add(nameBox);
            panel.Children.Add(executablePanel);
            panel.Children.Add(argsBox);
            panel.Children.Add(new TextBlock
            {
                Foreground = Application.Current.Resources["TextFillColorSecondaryBrush"] as Brush,
                Text = Lang.RuntimeEnvironmentPage_CustomRunnersNote,
                TextWrapping = TextWrapping.Wrap,
            });
            panel.Children.Add(errorText);

            string? addedMessage = null;
            var dialog = new ContentDialog
            {
                Title = Lang.RuntimeEnvironmentPage_AddCustomRunnerTitle,
                Content = panel,
                PrimaryButtonText = Lang.RuntimeEnvironmentPage_AddCustomRunner,
                SecondaryButtonText = Lang.Common_Cancel,
                DefaultButton = ContentDialogButton.Primary,
                XamlRoot = this.XamlRoot,
            };
            dialog.PrimaryButtonClick += (_, args) =>
            {
                try
                {
                    string name = nameBox.Text.Trim();
                    string executable = exeBox.Text.Trim();
                    if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(executable) || !Path.IsPathRooted(executable))
                    {
                        errorText.Text = Lang.RuntimeEnvironmentPage_CustomRunnerInvalid;
                        errorText.Visibility = Visibility.Visible;
                        args.Cancel = true;
                        return;
                    }
                    var result = _service.AddCustomRunner(name, executable, argsBox.Text);
                    if (!result.Success)
                    {
                        errorText.Text = result.Message;
                        errorText.Visibility = Visibility.Visible;
                        args.Cancel = true;
                        return;
                    }
                    addedMessage = result.Message;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Add custom runner");
                    errorText.Text = ex.Message;
                    errorText.Visibility = Visibility.Visible;
                    args.Cancel = true;
                }
            };
            if (await dialog.ShowAsync() == ContentDialogResult.Primary && addedMessage is not null)
            {
                Refresh();
                ShowInfo(addedMessage, InfoBarSeverity.Success);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Open add custom runner dialog");
            ShowInfo(ex.Message, InfoBarSeverity.Error);
        }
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


    private void Button_SaveSources_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var invalid = new List<string>();
            if (!_service.SetProtonSource(TextBox_ProtonSource.Text))
            {
                invalid.Add("Proton");
            }
            if (!_service.SetComponentSource(ComponentKind.Dxvk, TextBox_DxvkSource.Text))
            {
                invalid.Add("DXVK");
            }
            if (!_service.SetComponentSource(ComponentKind.Vkd3d, TextBox_Vkd3dSource.Text))
            {
                invalid.Add("VKD3D");
            }
            if (invalid.Count > 0)
            {
                TextBlock_SourceError.Text = string.Format(CultureInfo.CurrentCulture, Lang.RuntimeEnvironmentPage_SourceInvalidFormat, string.Join("、", invalid));
                TextBlock_SourceError.Visibility = Visibility.Visible;
                ShowInfo(Lang.RuntimeEnvironmentPage_SourcesInvalid, InfoBarSeverity.Error);
                return;
            }
            TextBlock_SourceError.Text = string.Empty;
            TextBlock_SourceError.Visibility = Visibility.Collapsed;
            Refresh();
            ShowInfo(Lang.RuntimeEnvironmentPage_SourcesSaved, InfoBarSeverity.Success);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Save component sources");
            TextBlock_SourceError.Text = ex.Message;
            TextBlock_SourceError.Visibility = Visibility.Visible;
            ShowInfo(ex.Message, InfoBarSeverity.Error);
        }
    }


    private void Button_CopyAllDiagnostics_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string text = string.Join(Environment.NewLine, Diagnostics);
            if (!string.IsNullOrWhiteSpace(text))
            {
                ClipboardHelper.SetText(text);
                ShowInfo(Lang.RuntimeEnvironmentPage_DiagnosticsCopied, InfoBarSeverity.Success);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Copy diagnostics");
            ShowInfo(ex.Message, InfoBarSeverity.Error);
        }
    }


    private void Button_OpenLogDirectory_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string folder = LinuxStartup.Paths.LogDirectory;
            Directory.CreateDirectory(folder);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "xdg-open",
                ArgumentList = { folder },
                UseShellExecute = false,
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Open log directory");
            ShowInfo(string.Format(CultureInfo.CurrentCulture, Lang.RuntimeEnvironmentPage_OpenLogFailedFormat, ex.Message), InfoBarSeverity.Error);
        }
    }


    private async void MenuItem_ResetPrefix_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string directory })
        {
            await RunMaintenanceAsync(directory, clean: false);
        }
    }


    private async void MenuItem_DeletePrefix_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string directory })
        {
            await RunMaintenanceAsync(directory, clean: true);
        }
    }


    private async Task RunMaintenanceAsync(string directory, bool clean)
    {
        try
        {
            string name = Prefixes.FirstOrDefault(x => x.Name == directory)?.GameName;
            if (string.IsNullOrWhiteSpace(name))
            {
                name = directory;
            }
            string title = clean
                ? Lang.RuntimeEnvironmentPage_DeletePrefixTitle
                : Lang.RuntimeEnvironmentPage_ResetPrefixTitle;
            string format = clean
                ? Lang.RuntimeEnvironmentPage_DeletePrefixConfirmFormat
                : Lang.RuntimeEnvironmentPage_ResetPrefixConfirmFormat;
            var dialog = new ContentDialog
            {
                Title = title,
                Content = string.Format(CultureInfo.CurrentCulture, format, name),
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
            ShowInfo(result.Message, result.Success ? InfoBarSeverity.Success : InfoBarSeverity.Error);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Maintain prefix {Directory}", directory);
            ShowInfo(ex.Message, InfoBarSeverity.Error);
        }
    }
}
