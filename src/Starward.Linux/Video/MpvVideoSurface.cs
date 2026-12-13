// 视频壁纸的呈现元素：把 mpv 渲染出的 GL 纹理零拷贝地画进 Uno 的帧画布。
//
// 负责什么：布局（等比铺满、居中裁切）、按设备像素调整渲染目标、每帧把借来的 SKImage 画到画布上。
// 不负责什么：解码与 FBO（MpvRenderPlayer）、什么时候播放哪个文件（AppBackground）。
// 何时更新：需要叠加色彩效果（与上游 CanvasEffect 对齐）、或要暴露暂停/淡入淡出时。
//
// 前提：Uno 的 Skia 后端在绘制时 GL 上下文是当前的，且 SKCanvasElement.RenderContext 给的就是这张画布
// 所属的 GRContext（fork 补丁，见 patches.md P33）。没有它就没法把同一上下文里的纹理包成 SKImage。

using System;
using Microsoft.UI.Xaml;
using SkiaSharp;
using Uno.WinUI.Graphics2DSK;
using Windows.Foundation;

namespace Starward.Linux.Video;

/// <summary>在 XAML 视觉树里播放视频的元素；画面直接来自 GPU 纹理，不经过任何 CPU 帧缓冲。</summary>
public sealed class MpvVideoSurface : SKCanvasElement
{
    private MpvRenderPlayer? _player;
    private string? _file;
    private bool _renderContextFailed;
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
        _player?.Play(file);
        Invalidate();
    }

    /// <summary>暂停或继续播放。</summary>
    public void SetPaused(bool paused) => _player?.SetPaused(paused);

    /// <summary>停止播放并回到空画面（文件仍保留，重新 Play 同一文件会重新加载）。</summary>
    public void Stop()
    {
        _file = null;
        _player?.Dispose();
        _player = null;
        _renderContextFailed = false;
        Invalidate();
    }

    protected override void RenderOverride(SKCanvas canvas, Size area)
    {
        if (area.Width < 1 || area.Height < 1 || _file is null)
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
            return;
        }

        if (_renderContextFailed)
        {
            return;
        }

        if (_player is null)
        {
            _player = MpvRenderPlayer.TryCreate(Invalidate);
            if (_player is null)
            {
                _renderContextFailed = true;
                return;
            }
        }

        if (!_player.EnsureRenderContext())
        {
            _renderContextFailed = true;
            return;
        }

        if (_player.Width == 0)
        {
            // 渲染上下文是这一帧才建起来的：下面的 Play 会把文件塞进去，画面下一帧出现。
            _player.Play(_file);
        }

        double scale = XamlRoot?.RasterizationScale ?? 1;
        int width = Math.Max(1, (int)Math.Ceiling(area.Width * scale));
        int height = Math.Max(1, (int)Math.Ceiling(area.Height * scale));
        _targetWidth = width;
        _targetHeight = height;
        _player.EnsureTarget(width, height);

        if (_player.HasPendingFrame())
        {
            _player.RenderFrame();
        }

        using SKImage? image = _player.BorrowImage(context);
        if (image is null)
        {
            return;
        }

        SKRect source = new(0, 0, image.Width, image.Height);
        SKRect destination = Fill(source, (float)area.Width, (float)area.Height);
        canvas.DrawImage(image, source, destination, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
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
