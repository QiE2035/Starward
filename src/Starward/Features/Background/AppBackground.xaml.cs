using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using CommunityToolkit.WinUI.Helpers;
using Microsoft.Extensions.Logging;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Starward.Core.HoYoPlay;
using Starward.Features.Codec;
using Starward.Features.ViewHost;
using Starward.Helpers;
using Starward.Linux.Video;
using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using System.Threading.Tasks;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage;
using Windows.System;
using Windows.UI;
using WinRT;


namespace Starward.Features.Background;

[INotifyPropertyChanged]
public sealed partial class AppBackground : UserControl
{

    public static AppBackground Current { get; private set; }


    private readonly ILogger<AppBackground> _logger = AppConfig.GetLogger<AppBackground>();

    private readonly BackgroundService _backgroundService = AppConfig.GetService<BackgroundService>();


    public AppBackground()
    {
        Current = this;
        this.InitializeComponent();
        this.Unloaded += AppBackground_Unloaded;
        WeakReferenceMessenger.Default.Register<MainWindowStateChangedMessage>(this, OnMainWindowStateChanged);
    }



    private void AppBackground_Unloaded(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        this.Unloaded -= AppBackground_Unloaded;
        CanvasDevice.GetSharedDevice().DeviceLost -= CanvasDevice_DeviceLost;
        DisposeVideoResource();
        WeakReferenceMessenger.Default.UnregisterAll(this);
    }



    public GameId CurrentGameId
    {
        get; set
        {
            if (field is null)
            {
                field = value;
                InitializeBackgroundImage();
            }
            field = value;
            _ = UpdateBackgroundAsync();
        }
    }

    public ImageSource? PlaceholderImageSource
    {
        get; set
        {
            if (field is SoftwareBitmapSource bitmapSource)
            {
                bitmapSource.Dispose();
            }
            SetProperty(ref field, value);
        }
    }

    public ImageSource? BackgroundImageSource
    {
        get; set
        {
            if (value is null && field is not null)
            {
                PlaceholderImageSource = field;
            }
            SetProperty(ref field, value);
        }
    }

    public string? ThemeImageUrl { get; set => SetProperty(ref field, value); }

    public bool IsUpdateBackgroundRunning { get; set => SetProperty(ref field, value); }

    public ObservableCollection<GameBackgroundModel>? GameBackgrounds { get; set => SetProperty(ref field, value); }

    public GameBackgroundModel? CurrentGameBackground { get; set => SetProperty(ref field, value); }


    private string? _lastBackgroundUrl;

    private string? _lastBackgroundFile;

    private CancellationTokenSource? _updateCancelTokenSource;


    private CancellationToken RefreshCancellationToken()
    {
        _updateCancelTokenSource?.Cancel();
        _updateCancelTokenSource = new();
        return _updateCancelTokenSource.Token;
    }



    private void InitializeBackgroundImage()
    {
        try
        {
            var file = BackgroundService.GetLastAppBackgroundFile(CurrentGameId);
            if (file != null)
            {
                if (!BackgroundService.FileIsSupportedVideo(file))
                {
                    BackgroundImageSource = new BitmapImage(new Uri(file));
                }
                try
                {
                    string? hex = AppConfig.AccentColor;
                    if (!string.IsNullOrWhiteSpace(hex))
                    {
                        Color color = ColorHelper.ToColor(hex);
                        AccentColorHelper.ChangeAppAccentColor(color);
                    }
                }
                catch { }
            }
            else
            {
                BackgroundImageSource = new BitmapImage(new Uri("ms-appx:///Assets/Image/UI_CutScene_1130320101A.png"));
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Initialize background image");
        }

    }


    public async Task UpdateBackgroundAsync()
    {
        CanvasDevice.GetSharedDevice().DeviceLost -= CanvasDevice_DeviceLost;
        CanvasDevice.GetSharedDevice().DeviceLost += CanvasDevice_DeviceLost;
        CancellationToken cancellationToken = RefreshCancellationToken();
        try
        {
            IsUpdateBackgroundRunning = true;
            GameBackgrounds = null;
            CurrentGameBackground = null;
            ThemeImageUrl = null;

            if (CurrentGameId is null)
            {
                DisposeVideoResource();
                BackgroundImageSource = new BitmapImage(new Uri("ms-appx:///Assets/Image/UI_CutScene_1130320101A.png"));
                return;
            }

            try
            {
                if (BackgroundService.TryGetCustomBgFilePath(CurrentGameId, out string? path))
                {
                    if (BackgroundService.FileIsSupportedVideo(path))
                    {
                        DisposeVideoResource();
                        StartMediaPlayer(path);
                        _lastBackgroundFile = path;
                    }
                    else
                    {
                        await SetImageBackgroundAsync(path, cancellationToken);
                    }
                    return;
                }
            }
            catch { }

            var timeoutToken = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, new CancellationTokenSource(1000).Token).Token;
            try
            {
                await UpdateGameBackgroundAsync(false, timeoutToken);
                return;
            }
            catch (OperationCanceledException) when (timeoutToken.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
            {
                string? path = BackgroundService.GetLastAppBackgroundFile(CurrentGameId);
                if (path is not null)
                {
                    await SetImageBackgroundAsync(path, cancellationToken);
                }
            }

            await UpdateGameBackgroundAsync(true, cancellationToken);

        }
        catch (OperationCanceledException) { }
        catch (COMException ex) when (ex.HResult == -2003292277)
        {
            // 0x88982F8B
            if (Path.GetExtension(_lastBackgroundUrl)?.StartsWith(".webp", StringComparison.OrdinalIgnoreCase) ?? false)
            {
                InAppToast.MainWindow?.ShowWithButton(InfoBarSeverity.Warning,
                                                      Lang.AppBackground_ImageDecodingFailed,
                                                      Lang.AppBackground_PleaseInstallTheWebPImageExtension,
                                                      Lang.SettingPage_Download,
                                                      async () => await Launcher.LaunchUriAsync(new("https://apps.microsoft.com/detail/9pg2dk419drg")));
            }
            else
            {
                InAppToast.MainWindow?.Warning(Lang.AppBackground_ImageDecodingFailed);
            }
            _logger.LogError(ex, "Cannot decode image: '{path}'", _lastBackgroundUrl);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Update background image");
            try
            {
                if (BackgroundService.GetFallbackBackgroundImage() is string path)
                {
                    await SetImageBackgroundAsync(path, cancellationToken);
                }
                else
                {
                    BackgroundImageSource = new BitmapImage(new Uri("ms-appx:///Assets/Image/UI_CutScene_1130320101A.png"));
                }
            }
            catch (Exception)
            {
                BackgroundImageSource = new BitmapImage(new Uri("ms-appx:///Assets/Image/UI_CutScene_1130320101A.png"));
            }
        }
        finally
        {
            if (!cancellationToken.IsCancellationRequested)
            {
                IsUpdateBackgroundRunning = false;
            }
        }
    }


    private async Task UpdateGameBackgroundAsync(bool imageBeforeVideo, CancellationToken cancellationToken)
    {
        (var models, var selected) = await _backgroundService.GetGameBackgroundsAsync(CurrentGameId, cancellationToken);
        GameBackgrounds = new(models);
        if (selected is not null)
        {
            if (selected.Type is 1 && selected.GameBackground.Type is GameBackground.BACKGROUND_TYPE_VIDEO)
            {
                if (imageBeforeVideo)
                {
                    _lastBackgroundUrl = selected.GameBackground.Background.Url;
                    await SetImageBackgroundAsync(selected.GameBackground, cancellationToken);
                }
                _lastBackgroundUrl = selected.GameBackground.Video.Url;
                await SetVideoBackgroundAsync(selected.GameBackground, cancellationToken);
            }
            else
            {
                _lastBackgroundUrl = selected.GameBackground.Background.Url;
                await SetImageBackgroundAsync(selected.GameBackground, cancellationToken);
            }
        }
        else
        {
            string? fallback = BackgroundService.GetFallbackBackgroundImage();
            if (fallback is not null)
            {
                await SetImageBackgroundAsync(fallback, cancellationToken);
            }
        }
        CurrentGameBackground = selected;
        SaveGameBackgroundSetting();
    }


    private async Task SetImageBackgroundAsync(GameBackground gameBackground, CancellationToken cancellationToken = default)
    {
        CancellationToken token = cancellationToken.CanBeCanceled ? cancellationToken : RefreshCancellationToken();
        try
        {
            if (!cancellationToken.CanBeCanceled)
            {
                IsUpdateBackgroundRunning = true;
            }
            string file = await _backgroundService.GetBackgroundFileAsync(gameBackground.Background.Url, token);
            await SetImageBackgroundAsync(file, token);
            ThemeImageUrl = string.IsNullOrWhiteSpace(gameBackground.Theme.Url) ? null : gameBackground.Theme.Url;
        }
        finally
        {
            if (!cancellationToken.CanBeCanceled)
            {
                IsUpdateBackgroundRunning = false;
            }
        }
    }


    private async Task SetImageBackgroundAsync(string file, CancellationToken cancellationToken)
    {
        if (_lastBackgroundFile == file)
        {
            return;
        }
        DisposeVideoResource();
        using var fs = File.OpenRead(file);
        var bitmapSource = new BitmapImage();
        await bitmapSource.SetSourceAsync(fs.AsRandomAccessStream());
        if (cancellationToken.IsCancellationRequested)
        {
            cancellationToken.ThrowIfCancellationRequested();
        }
        BackgroundImageSource = bitmapSource;

        if (Starward.Linux.Imaging.PixelSampler.TryReadBgra(file, out byte[] bgra, out int width, out int height))
        {
            Color? color = AccentColorHelper.GetAccentColor(bgra, width, height);
            AccentColorHelper.ChangeAppAccentColor(color);
            AppConfig.AccentColor = color?.ToHex();
        }
        _lastBackgroundFile = file;
        AppConfig.SetBg(CurrentGameId, Path.GetFileName(file));
    }


    private async Task SetVideoBackgroundAsync(GameBackground gameBackground, CancellationToken cancellationToken = default)
    {
        CancellationToken token = cancellationToken.CanBeCanceled ? cancellationToken : RefreshCancellationToken();
        try
        {
            if (!cancellationToken.CanBeCanceled)
            {
                IsUpdateBackgroundRunning = true;
            }
            string filePath = await _backgroundService.GetBackgroundFileAsync(gameBackground.Video.Url, token);
            if (_lastBackgroundFile == filePath)
            {
                return;
            }
            DisposeVideoResource();
            StartMediaPlayer(filePath);
            await ChangeAccentColorToImageFileAsync(gameBackground.Background.Url, token);
            ThemeImageUrl = string.IsNullOrWhiteSpace(gameBackground.Theme.Url) ? null : gameBackground.Theme.Url;
            _lastBackgroundFile = filePath;
        }
        finally
        {
            if (!cancellationToken.CanBeCanceled)
            {
                IsUpdateBackgroundRunning = false;
            }
        }

    }


    private void SaveGameBackgroundSetting()
    {
        if (GameBackgrounds != null && CurrentGameBackground != null)
        {
            int index = GameBackgrounds.IndexOf(CurrentGameBackground);
            if (index >= 0)
            {
                string content = $"{index};{string.Join(';', GameBackgrounds.Select(x => $"{x.Id},{x.Type}"))}";
                AppConfig.SetGameBackground(CurrentGameId, content);
            }
        }
        else
        {
            AppConfig.SetGameBackground(CurrentGameId, null);
        }
    }


    private void CanvasDevice_DeviceLost(CanvasDevice sender, object args)
    {
        try
        {
            sender.DeviceLost -= CanvasDevice_DeviceLost;
            _logger.LogWarning("Canvas device lost ({reason})", sender.GetDeviceLostReason());
            DispatcherQueue?.TryEnqueue(() =>
            {
                _lastBackgroundUrl = null;
                _lastBackgroundFile = null;
                _ = UpdateBackgroundAsync();

            });
        }
        catch { }
    }


    #region Video


    /// <summary>
    /// 视频壁纸的解码器。
    /// </summary>
    /// <remarks>
    /// 不用 <see cref="MediaPlayer"/>：Uno 在 Skia 下把 <c>CopyFrameToVideoSurface</c> 实现成
    /// <c>NotImplementedException</c>，拿不到任何一帧，画面只能停在静图。这里直接用 libvlc 解码成 BGRA。
    /// </remarks>
    private VideoWallpaperPlayer? _videoWallpaper;

    private WriteableBitmap? _videoBitmap;

    private SemaphoreSlim _videoSemaphore = new SemaphoreSlim(1, 1);

    public bool IsVideoPlaying { get; set => SetProperty(ref field, value); }

    public int VideoBgVolume
    {
        get; set
        {
            if (SetProperty(ref field, value))
            {
                AppConfig.VideoBgVolume = value;
            }
        }
    } = Math.Clamp(AppConfig.VideoBgVolume, 0, 100);


    public async void PlayPauseVideo()
    {
        try
        {
            if (CurrentGameBackground is null)
            {
                return;
            }
            if (CurrentGameBackground.GameBackground.Type is not GameBackground.BACKGROUND_TYPE_VIDEO)
            {
                return;
            }
            CurrentGameBackground.Type = CurrentGameBackground.Type is 1 ? 0 : 1;
            SaveGameBackgroundSetting();
            if (CurrentGameBackground.Type is 1)
            {
                await SetVideoBackgroundAsync(CurrentGameBackground.GameBackground);
            }
            else
            {
                await SetImageBackgroundAsync(CurrentGameBackground.GameBackground);
            }
        }
        catch { }
    }


    /// <summary>
    /// 启动视频壁纸。
    /// </summary>
    /// <remarks>
    /// 上游在这里检查 Windows 的 VP9 Video Extensions 并注册 Media Foundation 解码器；libvlc 自带
    /// VP9/Vorbis，那套扩展检测在 Linux 上没有意义，所以只保留「有没有可用的解码器」这一层判断。
    /// </remarks>
    private void StartMediaPlayer(string file)
    {
        _videoWallpaper = VideoWallpaperPlayer.TryCreate();
        if (_videoWallpaper is null)
        {
            _logger.LogWarning("libvlc is not available, the video background stays a still image");
            return;
        }
        _videoWallpaper.FrameReady += VideoWallpaper_FrameReady;
        _videoWallpaper.Failed += VideoWallpaper_Failed;
        _videoWallpaper.Play(file);
        IsVideoPlaying = true;
    }


    /// <summary>
    /// 把一帧画到壁纸上。
    /// </summary>
    private void VideoWallpaper_FrameReady(byte[] bgra, int width, int height)
    {
        // libvlc 在自己的线程上回调；壁纸是每帧都要重画的，直接投递到 UI 线程，
        // 拿不到信号量就丢帧（宁可掉帧也不要排队堆积）。
        if (!_videoSemaphore.Wait(0))
        {
            return;
        }
        var dispatcherQueue = DispatcherQueue;
        bool queued = dispatcherQueue is not null && dispatcherQueue.TryEnqueue(() =>
        {
            try
            {
                if (_videoBitmap is null
                    || _videoBitmap.PixelWidth != width || _videoBitmap.PixelHeight != height)
                {
                    _videoBitmap = new WriteableBitmap(width, height);
                    VideoOutput.Source = _videoBitmap;
                    VideoOutput.Visibility = Microsoft.UI.Xaml.Visibility.Visible;
                }
                using (var stream = _videoBitmap.PixelBuffer.AsStream())
                {
                    stream.Position = 0;
                    stream.Write(bgra, 0, Math.Min(bgra.Length, (int)_videoBitmap.PixelBuffer.Length));
                }
                _videoBitmap.Invalidate();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Draw a video background frame");
            }
            finally
            {
                _videoSemaphore.Release();
            }
        });
        if (!queued)
        {
            // The dispatcher is shutting down (window closing, application exiting): nobody will ever run the
            // lambda, so its "finally" never releases the slot. Hand the slot back here, otherwise every later
            // frame fails Wait(0) and the video background is stuck on the frame it reached.
            _videoSemaphore.Release();
            if (!_videoFrameDropped)
            {
                _videoFrameDropped = true;
                _logger.LogWarning("The dispatcher refused a video background frame, the picture stays as it is");
            }
        }
        else
        {
            _videoFrameDropped = false;
        }
    }


    /// <summary>Set once per run of refused frames, so a dying window logs a single line instead of one per frame.</summary>
    private bool _videoFrameDropped;


    private void VideoWallpaper_Failed(string message)
    {
        _logger.LogError("Video background playback failed: {Message}", message);
        DispatcherQueue?.TryEnqueue(() =>
        {
            IsVideoPlaying = false;
            InAppToast.MainWindow?.Warning(Lang.AppBackground_VideoDecodingFailed);
        });
    }


    private async Task ChangeAccentColorToImageFileAsync(string url, CancellationToken cancellationToken = default)
    {
        try
        {
            Color? color = await Task.Run(async () =>
            {
                string filePath = await _backgroundService.GetBackgroundFileAsync(url, cancellationToken);
                // Uno 没有实现 Windows.Graphics.Imaging.BitmapDecoder，取色改走 Skia 采样
                if (!Starward.Linux.Imaging.PixelSampler.TryReadBgra(filePath, out byte[] bgra, out int width, out int height))
                {
                    return null;
                }
                return AccentColorHelper.GetAccentColor(bgra, width, height);
            });
            if (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            if (color is not null)
            {
                AccentColorHelper.ChangeAppAccentColor(color);
                AppConfig.AccentColor = color?.ToHex();
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Prepare video overlay image");
        }
    }


    private void DisposeVideoResource()
    {
        if (_videoWallpaper is not null)
        {
            _videoWallpaper.FrameReady -= VideoWallpaper_FrameReady;
            _videoWallpaper.Failed -= VideoWallpaper_Failed;
            _videoWallpaper.Dispose();
            _videoWallpaper = null;
        }
        _videoBitmap = null;
        VideoOutput.Source = null;
        VideoOutput.Visibility = Microsoft.UI.Xaml.Visibility.Collapsed;
        IsVideoPlaying = false;
        BackgroundImageSource = null;
    }


    #endregion


    public async Task ChangeCurrentBackgroundIndexAsync(int value)
    {
        try
        {
            if (GameBackgrounds is null)
            {
                return;
            }
            if (value < 0 || value >= GameBackgrounds.Count)
            {
                return;
            }
            GameBackgroundModel model = GameBackgrounds[value];
            if (CurrentGameBackground == model)
            {
                return;
            }
            if (model.Type is 1)
            {
                await SetVideoBackgroundAsync(model.GameBackground);
            }
            else
            {
                await SetImageBackgroundAsync(model.GameBackground);
            }
            CurrentGameBackground = model;
            SaveGameBackgroundSetting();
        }
        catch { }
    }



    private void OnMainWindowStateChanged(object _, MainWindowStateChangedMessage message)
    {
        try
        {
            if (_videoWallpaper is not null)
            {
                if (message.Activate)
                {
                    SetVideoPaused(false, "activated");
                }
                else if (message.Hide || message.SessionLock)
                {
                    SetVideoPaused(true, message.SessionLock ? "session locked" : "hidden");
                }
            }
        }
        catch { }
    }


    /// <summary>
    /// Applies the pause state and logs the transitions: the two ways to resume are a window activation and the end
    /// of a screen lock, and only the log tells which one actually arrived.
    /// </summary>
    private void SetVideoPaused(bool paused, string reason)
    {
        _videoWallpaper?.SetPaused(paused);
        if (_videoPaused != paused)
        {
            _videoPaused = paused;
            _logger.LogInformation("Video background {State} ({Reason})", paused ? "paused" : "resumed", reason);
        }
    }


    private bool? _videoPaused;



    public async Task CopyCurrentBackgroundAsync()
    {
        try
        {
            if (CurrentGameBackground is null)
            {
                return;
            }
            string path;
            if (CurrentGameBackground.GameBackground.Type is GameBackground.BACKGROUND_TYPE_VIDEO && IsVideoPlaying)
            {
                path = await _backgroundService.GetBackgroundFileAsync(CurrentGameBackground.GameBackground.Video.Url);
            }
            else
            {
                path = await _backgroundService.GetBackgroundFileAsync(CurrentGameBackground.GameBackground.Background.Url);
            }
            var file = await StorageFile.GetFileFromPathAsync(path);
            ClipboardHelper.SetStorageItems(DataPackageOperation.Copy, file);
            InAppToast.MainWindow?.Information(Lang.Common_CopiedToClipboard);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Copy current background image {GameId}", CurrentGameId);
        }
    }



    public async Task SaveCurrentBackgroundAsync()
    {
        try
        {
            if (CurrentGameBackground is null)
            {
                return;
            }
            string path;
            if (CurrentGameBackground.GameBackground.Type is GameBackground.BACKGROUND_TYPE_VIDEO && IsVideoPlaying)
            {
                path = await _backgroundService.GetBackgroundFileAsync(CurrentGameBackground.GameBackground.Video.Url);
            }
            else
            {
                path = await _backgroundService.GetBackgroundFileAsync(CurrentGameBackground.GameBackground.Background.Url);
            }
            var savePath = await FileDialogHelper.OpenSaveFileDialogAsync(this.XamlRoot, Path.GetFileName(path));
            if (!string.IsNullOrWhiteSpace(savePath))
            {
                File.Copy(path, savePath, true);
                var file = await StorageFile.GetFileFromPathAsync(savePath);
                var options = new FolderLauncherOptions();
                options.ItemsToSelect.Add(file);
                await Launcher.LaunchFolderAsync(await file.GetParentAsync(), options);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Save as current background image {GameId}", CurrentGameId);
        }
    }


}
