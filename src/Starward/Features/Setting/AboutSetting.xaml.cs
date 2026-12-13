using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Starward.Features.Update;
using System;
using System.Threading.Tasks;


namespace Starward.Features.Setting;

public sealed partial class AboutSetting : PageBase
{


    private readonly ILogger<AboutSetting> _logger = AppConfig.GetLogger<AboutSetting>();


    public AboutSetting()
    {
        this.InitializeComponent();
    }




    /// <summary>
    /// 预览版
    /// </summary>
    public bool EnablePreviewRelease
    {
        get; set
        {
            if (SetProperty(ref field, value))
            {
                AppConfig.EnablePreviewRelease = value;
            }
        }
    } = AppConfig.EnablePreviewRelease;


    /// <summary>
    /// 是最新版
    /// </summary>
    public string? LatestVersion { get; set => SetProperty(ref field, value); }


    /// <summary>
    /// 更新错误文本
    /// </summary>
    public string? UpdateErrorText { get; set => SetProperty(ref field, value); }


    /// <summary>
    /// 检查更新
    /// </summary>
    /// <returns></returns>
    [RelayCommand]
    private async Task CheckUpdateAsync()
    {
        try
        {
            LatestVersion = null;
            UpdateErrorText = null;
            // 更新只查 AUR：拿到版本号就用 pacman 升级，不在这里下载任何东西（requirements.md R4.10）。
            var status = await AppConfig.GetService<UpdateService>().CheckForUpdateAsync();
            if (status.HasUpdate)
            {
                LatestVersion = status.AvailableVersion;
                new UpdateWindow().Activate();
            }
            else if (status.Source is "unknown")
            {
                UpdateErrorText = status.Message;
            }
            else
            {
                LatestVersion = status.AvailableVersion ?? status.CurrentVersion;
            }
        }
        catch (Exception ex)
        {
            UpdateErrorText = ex.Message;
            _logger.LogError(ex, "Check update");
        }
    }




}
