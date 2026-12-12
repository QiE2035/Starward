// CanvasSwapChain: Win2D's presentation surface, implemented over an SKSurface.
//
// Responsible for: the constructor upstream uses (device, size, dpi, pixel format, buffer count,
//                  alpha mode), CreateDrawingSession(), Present() and ResizeBuffers(), so the HDR
//                  luminance preview and the image viewer compile and render on Skia.
// Not responsible for: the XAML host (see CanvasSwapChainPanel) or GPU presentation — the surface is
//                      raster and gets blitted into the panel on Present().
// Update when: upstream starts calling swap chain members that are not listed here.

using System;
using System.IO;
using SkiaSharp;
using Windows.Foundation;
using Windows.Graphics.DirectX;

namespace Microsoft.Graphics.Canvas;

/// <summary>Win2D <c>CanvasSwapChain</c>.</summary>
public sealed class CanvasSwapChain : IDisposable
{
    private SKSurface _surface;
    private int _pixelWidth;
    private int _pixelHeight;

    public CanvasSwapChain(CanvasDevice device, float width, float height, float dpi, DirectXPixelFormat format, int bufferCount, CanvasAlphaMode alphaMode)
    {
        Dpi = dpi <= 0 ? 96f : dpi;
        Format = format;
        AlphaMode = alphaMode;
        _pixelWidth = Math.Max(1, (int)(width * Dpi / 96f));
        _pixelHeight = Math.Max(1, (int)(height * Dpi / 96f));
        _surface = CreateSurface(_pixelWidth, _pixelHeight);
    }

    /// <summary>Raised after <see cref="Present"/> copied the surface out, so a host can refresh.</summary>
    public event EventHandler? Presented;

    public float Dpi { get; }

    public DirectXPixelFormat Format { get; }

    public CanvasAlphaMode AlphaMode { get; }

    public Size Size => new((double)_pixelWidth * 96 / Dpi, (double)_pixelHeight * 96 / Dpi);

    public BitmapSize SizeInPixels => new((int)_pixelWidth, (int)_pixelHeight);

    private SKSurface CreateSurface(int width, int height)
    {
        var info = new SKImageInfo(width, height, CanvasDevice.ToColorType(Format), SKAlphaType.Premul);
        return SKSurface.Create(info) ?? throw new InvalidOperationException($"Skia could not allocate a {width}x{height} surface.");
    }

    /// <summary>Win2D's DPI-aware resize; the Skia backbuffer simply takes the new size.</summary>
    public void ResizeBuffers(int width, int height, float dpi) => ResizeBuffers(width, height);

    /// <summary>
    /// Win2D also passes the buffer format and buffer count. A Skia surface is one RGBA buffer, so those two
    /// arguments cannot be honoured; the size and DPI are, which is what the caller is actually changing.
    /// </summary>
    public void ResizeBuffers(float width, float height, float dpi, DirectXPixelFormat format, int numberOfBuffers)
        => ResizeBuffers((int)width, (int)height);

    public CanvasDrawingSession CreateDrawingSession() => new(_surface.Canvas, _surface);

    /// <summary>Clears to the given colour first, as Win2D's swap chain does.</summary>
    public CanvasDrawingSession CreateDrawingSession(global::Windows.UI.Color clearColor)
    {
        var session = CreateDrawingSession();
        session.Clear(clearColor);
        return session;
    }

    public void Present()
    {
        Presented?.Invoke(this, EventArgs.Empty);
    }

    public void ResizeBuffers(float width, float height) => ResizeBuffers((int)width, (int)height);

    /// <summary>Win2D lets callers pass floats and a DPI; the DPI is honoured by <see cref="Dpi"/>.</summary>
    public void ResizeBuffers(float width, float height, float dpi) => ResizeBuffers((int)width, (int)height);

    public void ResizeBuffers(int width, int height)
    {
        _pixelWidth = Math.Max(1, width);
        _pixelHeight = Math.Max(1, height);
        _surface.Dispose();
        _surface = CreateSurface(_pixelWidth, _pixelHeight);
    }

    /// <summary>The current pixels; the host panel reads this when it wants to show the surface.</summary>
    internal SKImage Snapshot() => _surface.Snapshot();

    public void Dispose()
    {
        _surface.Dispose();
        Presented = null;
    }
}
