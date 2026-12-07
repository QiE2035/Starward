// CanvasCommandList / CanvasImageSource: deferred drawing surfaces, Skia-backed.
//
// Responsible for: the two Win2D surfaces upstream draws into and then uses as an image source —
//                  widget card layers, the moving wallpaper and the capture preview frames.
// Not responsible for: GPU residency. Both keep an SKSurface in CPU memory and snapshot on demand.
// Update when: upstream starts using command-list or image-source members that are not mirrored.

using System;
using SkiaSharp;
using Windows.Foundation;
using Windows.UI;

namespace Microsoft.Graphics.Canvas;

/// <summary>Recorded drawing that can later be used as an image source.</summary>
public sealed class CanvasCommandList : ICanvasImage, global::Windows.Graphics.Effects.IGraphicsEffectSource, IDisposable
{
    private readonly SKSurface _surface;

    public CanvasCommandList(CanvasDevice device, float width = 512, float height = 512)
    {
        Device = device;
        _surface = SKSurface.Create(new SKImageInfo(
            Math.Max(1, (int)width), Math.Max(1, (int)height), SKColorType.Bgra8888, SKAlphaType.Premul));
    }

    public CanvasDevice Device { get; }

    public int Width => _surface.Canvas.DeviceClipBounds.Width;

    public int Height => _surface.Canvas.DeviceClipBounds.Height;

    public Rect Bounds => new(0, 0, Width, Height);

    public Size Size => new(Width, Height);

    public BitmapSize SizeInPixels => new((int)Width, (int)Height);

    /// <summary>Clears to the given colour first, as Win2D's command list does.</summary>
    public CanvasDrawingSession CreateDrawingSession(global::Windows.UI.Color clearColor)
    {
        var session = CreateDrawingSession();
        session.Clear(clearColor);
        return session;
    }

    public CanvasDrawingSession CreateDrawingSession() => new(_surface.Canvas, _surface);

    public SKImage ToSkImage() => _surface.Snapshot();

    internal SKSurface Surface => _surface;

    public void Dispose() => _surface.Dispose();
}

/// <summary>Fixed-size image surface that upstream draws video frames into.</summary>
public sealed class CanvasImageSource : global::Microsoft.UI.Xaml.Media.ImageSource, ICanvasImage, IDisposable
{
    private readonly SKSurface _surface;

    public CanvasImageSource(CanvasDevice device, float width, float height, float dpi)
    {
        Device = device;
        Dpi = dpi;
        Width = Math.Max(1, (int)width);
        Height = Math.Max(1, (int)height);
        _surface = SKSurface.Create(new SKImageInfo(Width, Height, SKColorType.Bgra8888, SKAlphaType.Premul));
    }

    public CanvasDevice Device { get; }

    public float Dpi { get; }

    public int Width { get; }

    public int Height { get; }

    public Rect Bounds => new(0, 0, Width, Height);

    public Size Size => new(Width, Height);

    public BitmapSize SizeInPixels => new((int)Width, (int)Height);

    public CanvasDrawingSession CreateDrawingSession(Color clearColor)
    {
        _surface.Canvas.Clear(new SKColor(clearColor.R, clearColor.G, clearColor.B, clearColor.A));
        return new CanvasDrawingSession(_surface.Canvas, _surface);
    }

    public SKImage ToSkImage() => _surface.Snapshot();

    internal SKSurface Surface => _surface;

    public void Dispose() => _surface.Dispose();
}
