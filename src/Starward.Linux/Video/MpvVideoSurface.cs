// 视频壁纸的呈现元素：把 mpv 渲染出的 GL 纹理零拷贝地画进 Uno 的帧画布。
//
// 负责什么：布局（等比铺满、居中裁切）、按设备像素调整渲染目标、每帧把借来的 SKImage 画到画布上。
// 不负责什么：解码与 FBO（MpvRenderPlayer）、什么时候播放哪个文件（AppBackground）。
// 何时更新：需要叠加色彩效果（与上游 CanvasEffect 对齐）、或要暴露暂停/淡入淡出时。
//
// 前提：Uno 的 Skia 后端在绘制时 GL 上下文是当前的，且 SKCanvasElement.RenderContext 给的就是这张画布
// 所属的 GRContext（fork 补丁，见 patches.md P33）。没有它就没法把同一上下文里的纹理包成 SKImage。

using System;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using SkiaSharp;
using Uno.WinUI.Graphics2DSK;
using Windows.Foundation;

namespace Starward.Linux.Video;

/// <summary>在 XAML 视觉树里播放视频的元素；画面直接来自 GPU 纹理，不经过任何 CPU 帧缓冲。</summary>
public sealed class MpvVideoSurface : SKCanvasElement
{
    private string? _file;
    private bool _renderContextFailed;
    private int _contextRetries;
    private bool _reportedBorrowFailure;
    private int _nullImages;
    private int _drawnImages;
    private int _paints;
    private void ReportCounters() => Logger.Info($"[diag] drawn={_drawnImages} null={_nullImages}");
    private bool _reportedFirstPaint;
    private bool _reportedContextMissing;
    private bool _reportedContextLost;
    private string? _playingFile;
    private bool _frameCallbackAttached;

    // 设备像素尺寸，用来给 mpv 定渲染目标；跟着元素大小和 DPI 变。
    private int _targetWidth;
    private int _targetHeight;

    public MpvVideoSurface()
    {
        IsHitTestVisible = false;
        Loaded += (_, _) => Logger.Info($"[diag] loaded size={ActualWidth}x{ActualHeight} vis={Visibility}");
        SizeChanged += (_, e) => Logger.Info($"[diag] size changed to {e.NewSize.Width}x{e.NewSize.Height}");
        Unloaded += (_, _) => Logger.Info("[diag] unloaded");
    }

    /// <summary>当前播放的文件；null 表示还没开始。</summary>
    public string? Source => _file;

    /// <summary>开始循环播放给定文件（重复调用同一文件是空操作）。</summary>
    public void Play(string file)
    {
        if (string.IsNullOrEmpty(file))
        {
            Stop();
            return;
        }

        if (string.Equals(_file, file, StringComparison.Ordinal))
        {
            return;
        }

        _file = file;

        // 播放器在 LinuxEntryPoint 里预热（mpv 句柄只能在 Uno 启动前创建），这里只接管它的"有新帧"回调。
        if (_paints < 3) { Logger.Info("[diag] step A"); }
        MpvRenderPlayer? player = MpvRenderPlayer.Shared;
        if (player is null)
        {
            if (!_reportedContextMissing)
            {
                _reportedContextMissing = true;
                Logger.Warn("video: no mpv instance was prewarmed; the video background stays on the still image");
            }
            return;
        }

        player.AttachFrameCallback(Invalidate);
        player.Play(file);
        Invalidate();
    }

    /// <summary>暂停或继续播放。</summary>
    public void SetPaused(bool paused) => MpvRenderPlayer.Shared?.SetPaused(paused);

    /// <summary>停止播放并回到空画面（文件仍保留，重新 Play 同一文件会重新加载）。</summary>
    public void Stop()
    {
        _file = null;
        // 只停文件，不销毁 mpv：句柄在 Uno 启动之后无法重建。
        MpvRenderPlayer.Shared?.Stop();
        Invalidate();
    }

    protected override void RenderOverride(SKCanvas canvas, Size area)
    {
        if (_paints < 3 || _paints % 60 == 0)
        {
            Logger.Info($"[diag] paint #{_paints} area={area.Width}x{area.Height} file={(string.IsNullOrEmpty(_file) ? "none" : "set")} vis={Visibility}");
        }

        if (area.Width < 1 || area.Height < 1)
        {
            return;
        }

        // 实验开关：把 mpv 的 GL 纹理合成进 Uno 的 Skia 画布这条路还没走通（宿主 present 在同一上下文里
        // 收尾，mpv 留下的状态会污染整窗）。默认关闭，只留静态海报，等渲染改到 paint 之外再打开。
        if (Environment.GetEnvironmentVariable("STARWARD_MPV_EXPERIMENT") is not "1")
        {
            return;
        }

        if (_file is null || Environment.GetEnvironmentVariable("STARWARD_VIDEO_OFF") is "1")
        {
            return;
        }

        GRContext? context = RenderContext;
        if (context is null)
        {
            // 软件面（或非 GL 后端）上没有可借用的上下文；只提示一次，不刷日志。
            if (!_reportedContextMissing)
            {
                _reportedContextMissing = true;
                Logger.Info("video: the drawing surface exposes no GL context; video background is not drawn");
            }

            // 后端的 GRContext 是第一次 present 时才建的，而本元素第一次绘制时还没有它，也没有任何东西会
            // 主动触发下一帧——只有 mpv 的帧回调会 Invalidate，而 mpv 正是因为没有上下文才没启动。
            // 这里自己排一次重绘把这个先有鸡还是先有蛋的环打开；仍拿不到就按不支持处理。
            if (_contextRetries++ < 3)
            {
                DispatcherQueue.TryEnqueue(Invalidate);
            }
            return;
        }

        if (_paints < 3) { Logger.Info("[diag] passed the context null check"); }
        if (_renderContextFailed)
        {
            if (_paints < 3) { Logger.Info("[diag] flagged: render context failed earlier"); }
            return;
        }

        MpvRenderPlayer? player = MpvRenderPlayer.Shared;
        if (player is null)
        {
            if (_paints < 3) { Logger.Warn("[diag] return: no shared player"); }
            return;
        }

        bool ready;
        try
        {
            ready = player.EnsureRenderContext();
        }
        catch (Exception ex)
        {
            Logger.Error($"video: creating the mpv render context threw {ex.GetType().Name}: {ex.Message}");
            return;
        }

        if (_paints < 3) { Logger.Info($"[diag] step B ready={ready}"); }
        if (!ready)
        {
            if (!_renderContextFailed)
            {
                _renderContextFailed = true;
                Logger.Warn("video: the mpv render context could not be created; the video background stays on the still image");
            }
            return;
        }

        if (!string.Equals(_playingFile, _file, StringComparison.Ordinal))
        {
            // 只在换文件时装载：渲染上下文是某一帧才建起来的，而宽度要等 EnsureTarget 才有，
            // 用它判断"上下文刚建好"会让每一帧都重新 loadfile，解码永远起不来。
            _playingFile = _file;
            if (!_frameCallbackAttached)
            {
                // 没有"有新帧"的回调就没有任何东西会触发重绘，画面停在第一帧。
                _frameCallbackAttached = true;
                player.AttachFrameCallback(Invalidate);
            }

            try
            {
                player.Play(_file);
            }
            catch (Exception ex)
            {
                Logger.Error($"video: mpv refused to load {_file}: {ex.GetType().Name}: {ex.Message}");
            }
        }

        if (_paints < 3) { Logger.Info("[diag] step C"); }
        double scale = XamlRoot?.RasterizationScale ?? 1;
        int width = Math.Max(1, (int)Math.Ceiling(area.Width * scale));
        int height = Math.Max(1, (int)Math.Ceiling(area.Height * scale));
        _targetWidth = width;
        _targetHeight = height;

        // 宿主在另一个线程上 present，present 会把上下文解绑；SKCanvasVisual 在本回调之前绑的那一次随时
        // 可能已经失效（实测一半的帧里 glXGetCurrentContext 已经是 0）。所以贴着 GL 调用重新取一次绑定，
        // 并且用我们自己的入口点验证它真的生效，不生效就重试。
        bool bound = EnsureVerifiedContext();
        if (_paints < 3) { Logger.Info($"[diag] ctx before bind ok={bound} shared={player is not null} width={player.Width}"); }
        if (!bound)
        {
            if (!_reportedContextLost)
            {
                _reportedContextLost = true;
                Logger.Warn("video: the OpenGL context could not be bound; the video background is skipped");
            }
            return;
        }

        player.EnsureTarget(width, height);

        if (player.HasPendingFrame())
        {
            // mpv 会改动借来上下文里的绑定/视口/混合/程序对象，而这张画布还没画完；还原成进门时的样子，
            // 否则 Skia 用脏状态画剩下的元素，表现是整窗变黑。
            using (MpvGlState.Capture())
            {
                player.RenderFrame();
            }
        }

        _paints++;
        if (_paints <= 5)
        {
            Logger.Info($"[diag] entry ctx=0x{LibGl.glXGetCurrentContext():X} drawable=0x{LibGl.glXGetCurrentDrawable():X} version={(LibGl.glGetString(LibGl.Version) == IntPtr.Zero ? "none" : "ok")}");
        }
        if (_paints % 30 == 0)
        {
            var pixel = player.ReadCenterPixel();
            Logger.Info($"[diag] painted: target centre={pixel.R},{pixel.G},{pixel.B},{pixel.A} hasPending={player.HasPendingFrame()}");
            ReportCounters();
        }
        if (player.RenderedFrames == 0)
        {
            // 纹理还没被 mpv 画过，此时借用就是一张未定义的图（实测表现为整片噪点）。
            return;
        }

        SKImage? image = player.TakeFrameImage(context);
        if (image is null)
        {
            _nullImages++;
            if (!_reportedBorrowFailure)
            {
                _reportedBorrowFailure = true;
                Logger.Warn($"video: the borrowed image was null (texture={player.TextureId} size={player.Width}x{player.Height})");
            }
            return;
        }
        _drawnImages++;

        SKRect source = new(0, 0, image.Width, image.Height);
        SKRect destination = Fill(source, (float)area.Width, (float)area.Height);
        canvas.DrawImage(image, source, destination, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None));
    }

    /// <summary>
    /// 重新绑定 GL 上下文并确认生效。宿主在另一个线程 present 时会解绑，<see cref="SKCanvasElement"/> 在回调
    /// 之前绑的那一次因此可能已经失效；这里用不回滚的绑定重来一次，由外层的 restore 作用域负责收尾。
    /// </summary>
    private bool EnsureVerifiedContext(int attempts = 8)
    {
        for (int attempt = 0; attempt < attempts; attempt++)
        {
            if (EnsureRenderContext() && LibGl.glXGetCurrentContext() != IntPtr.Zero)
            {
                return true;
            }

            System.Threading.Thread.Sleep(1);
        }

        return false;
    }

    /// <summary>等比铺满目标框并居中裁切——与上游 <c>Stretch=UniformToFill</c> 的观感一致。</summary>
    private static SKRect Fill(SKRect source, float width, float height)
    {
        float scale = MathF.Max(width / source.Width, height / source.Height);
        float scaledWidth = source.Width * scale;
        float scaledHeight = source.Height * scale;
        float left = (width - scaledWidth) / 2f;
        float top = (height - scaledHeight) / 2f;
        return new SKRect(left, top, left + scaledWidth, top + scaledHeight);
    }

    /// <summary>设备像素下的渲染尺寸，供诊断用。</summary>
    public (int Width, int Height) TargetPixelSize => (_targetWidth, _targetHeight);
}

