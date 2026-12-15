// 视频壁纸的呈现元素：把 mpv 渲染出的 GL 纹理零拷贝地画进 Uno 的帧画布。
//
// 负责什么：布局（等比铺满、居中裁切）、按设备像素调整渲染目标、每帧把播放器环形池的 SKImage 画到画布上。
// 不负责什么：解码、FBO 与槽纹理所有权（MpvRenderPlayer）、什么时候播放哪个文件（AppBackground）。
// 何时更新：需要叠加色彩效果（与上游 CanvasEffect 对齐）、或要暴露暂停/淡入淡出时。
//
// 前提：Uno 的 Skia 后端在绘制时 GL 上下文是当前的，且 SKCanvasElement.RenderContext 给的就是这张画布
// 所属的 GRContext（fork 补丁，见 patches.md P33）。没有它就没法把同一上下文里的纹理包成 SKImage。

using System;
using System.Threading;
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

    private int _invalidatePending;
    private bool _reportedBorrowFailure;
    private bool _reportedContextMissing;

    // 设备像素尺寸，用来给 mpv 定渲染目标；跟着元素大小和 DPI 变。
    private int _targetWidth;
    private int _targetHeight;

    public MpvVideoSurface()
    {
        IsHitTestVisible = false;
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

        player.AttachFrameCallback(OnFrameReady);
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
        if (area.Width < 1 || area.Height < 1)
        {
            return;
        }

        if (_file is null)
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

        if (_renderContextFailed)
        {
            return;
        }

        MpvRenderPlayer? player = MpvRenderPlayer.Shared;
        if (player is null)
        {
            return;
        }

        if (!player.EnsureRenderContext())
        {
            _renderContextFailed = true;
            return;
        }

        if (player.Width == 0)
        {
            // 渲染上下文是这一帧才建起来的：下面的 Play 会把文件塞进去，画面下一帧出现。
            player.Play(_file);
        }

        double scale = XamlRoot?.RasterizationScale ?? 1;
        int width = Math.Max(1, (int)Math.Ceiling(area.Width * scale));
        int height = Math.Max(1, (int)Math.Ceiling(area.Height * scale));
        _targetWidth = width;
        _targetHeight = height;
        player.EnsureTarget(width, height);

        SKImage? image = player.TakeFrameImage(context);
        if (image is null)
        {
            if (!_reportedBorrowFailure)
            {
                _reportedBorrowFailure = true;
                Logger.Warn($"video: the frame image was null (size={player.Width}x{player.Height})");
            }
            return;
        }

        SKRect source = new(0, 0, image.Width, image.Height);
        SKRect destination = Fill(source, (float)area.Width, (float)area.Height);
        canvas.DrawImage(image, source, destination, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));

        // 这里绝不调用 context.Flush()：当前是 UI 线程的录制阶段，而 Uno 的 GRContext 正被
        // X11RenderThread 用来提交上一帧；在这里 flush 会与渲染线程并发操作同一个 GrDrawingManager，
        // 实测会踩坏 OpsTask（tryConcat 空指针）或在 bindTexture 里 SIGSEGV。
        // 槽纹理由 MpvRenderPlayer 持有且延迟若干帧才复用，帧末由 Uno 正常提交即可。
    }

    /// <summary>mpv 的渲染线程回调：把"该重画了"合并成一次 UI 线程的重绘请求。</summary>
    private void OnFrameReady()
    {
        // 直接在这里调 Invalidate 会让合成器在另一条线程上被要求重画，实测整窗在两份内容之间来回跳（一半帧
        // 是视频、一半帧是空背景）。挪回 UI 线程并合并同一时刻的多次请求。
        if (Interlocked.Exchange(ref _invalidatePending, 1) != 0)
        {
            return;
        }

        if (!DispatcherQueue.TryEnqueue(() =>
        {
            Volatile.Write(ref _invalidatePending, 0);
            Invalidate();
        }))
        {
            Volatile.Write(ref _invalidatePending, 0);
        }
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
