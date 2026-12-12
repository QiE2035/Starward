// CanvasRenderTarget: Win2D's offscreen surface, implemented as a bitmap plus a Skia surface over it.
//
// Responsible for: CreateDrawingSession() and the buffer precision upstream asks for, so the widget and
//                  screenshot code paths can render offscreen.
// Not responsible for: swap chains (they need an XAML panel, tracked separately).
// Update when: upstream starts using render target members that are not listed here.

using SkiaSharp;
using Windows.Graphics.DirectX;

namespace Microsoft.Graphics.Canvas;

/// <summary>Win2D <c>CanvasRenderTarget</c>.</summary>
public sealed class CanvasRenderTarget : CanvasBitmap
{
    private SKSurface? _surface;

    public CanvasRenderTarget(CanvasDevice device, double width, double height, float dpi, DirectXPixelFormat format, CanvasAlphaMode alphaMode)
        : this(device, (float)width, (float)height, dpi, format, alphaMode)
    {
    }

    public CanvasRenderTarget(CanvasDevice device, float width, float height, float dpi, DirectXPixelFormat format, CanvasAlphaMode alphaMode)
        : this(device, (int)(width * dpi / 96f), (int)(height * dpi / 96f), dpi, format, alphaMode)
    {
    }

    public CanvasRenderTarget(CanvasDevice device, int pixelWidth, int pixelHeight, float dpi, DirectXPixelFormat format, CanvasAlphaMode alphaMode)
        : base(pixelWidth, pixelHeight, dpi, format)
    {
        AlphaMode = alphaMode;
    }

    /// <summary>Alpha mode the target was created with; Skia always stores premultiplied pixels.</summary>
    public CanvasAlphaMode AlphaMode { get; }

    /// <summary>Win2D buffer precision knob; Skia picks precision from the pixel format.</summary>
    public CanvasBufferPrecision BufferPrecision => Format switch
    {
        DirectXPixelFormat.R16G16B16A16Float or DirectXPixelFormat.R32G32B32A32Float => CanvasBufferPrecision.Precision16Float,
        _ => CanvasBufferPrecision.Precision8UIntNormalized,
    };

    /// <summary>Opens a drawing session that paints straight into this target's pixels.</summary>
    public CanvasRenderTarget(CanvasDevice device, float width, float height, float dpi)
        : this(device, width, height, dpi, DirectXPixelFormat.B8G8R8A8UIntNormalized, CanvasAlphaMode.Premultiplied)
    {
    }

    /// <summary>Clears to the given colour before handing back the session, as Win2D does.</summary>
    public CanvasDrawingSession CreateDrawingSession(global::Windows.UI.Color clearColor)
    {
        var session = CreateDrawingSession();
        session.Clear(clearColor);
        return session;
    }

    public CanvasDrawingSession CreateDrawingSession()
    {
        _surface ??= SKSurface.Create(SkiaBitmap.Info, SkiaBitmap.GetPixels(), SkiaBitmap.RowBytes);
        return new CanvasDrawingSession(_surface.Canvas, _surface, ownsSurface: false);
    }

    public new void Dispose()
    {
        _surface?.Dispose();
        _surface = null;
        base.Dispose();
    }
}
