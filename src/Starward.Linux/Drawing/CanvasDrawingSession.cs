// CanvasDrawingSession: Win2D's immediate-mode draw surface, implemented over SKCanvas.
//
// Responsible for: the draw calls upstream makes (Clear, DrawImage, FillRectangle, DrawLine, DrawGeometry,
//                  DrawTextLayout) plus the option properties those calls read.
// Not responsible for: effects/layers (they arrive with the Effects seam) or text layout construction.
// Update when: upstream calls a member that is missing; the compiler names it.

using System;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.Graphics.Canvas.Text;
using System.Numerics;
using Microsoft.Graphics.Canvas.Effects;
using SkiaSharp;
using Windows.Foundation;
using Windows.UI;

namespace Microsoft.Graphics.Canvas;

/// <summary>Win2D <c>CanvasDrawingSession</c> over an <see cref="SKCanvas"/>.</summary>
public sealed class CanvasDrawingSession : IDisposable
{
    private readonly SKCanvas _canvas;
    private readonly SKSurface? _surface;
    private readonly bool _ownsSurface;

    internal CanvasDrawingSession(SKCanvas canvas, SKSurface? surface = null, bool ownsSurface = false)
    {
        _canvas = canvas;
        _surface = surface;
        _ownsSurface = ownsSurface;
    }

    /// <summary>Win2D antialias switch; Skia paints antialias per paint, so this is honoured on each call.</summary>
    public bool Antialias { get; set; } = true;

    /// <summary>Win2D primitive blend; only SourceOver and Copy map onto Skia directly.</summary>
    public CanvasBlend Blend { get; set; } = CanvasBlend.SourceOver;

    /// <summary>Fills the whole surface with one colour, ignoring the current transform.</summary>
    /// <summary>Win2D accepts a Vector4 in the HDR path; channel values are 0..1.</summary>
    public void Clear(System.Numerics.Vector4 color) => Clear(Color.FromArgb(
        ToByte(color.W), ToByte(color.X), ToByte(color.Y), ToByte(color.Z)));

    private static byte ToByte(float value) => (byte)Math.Clamp((int)MathF.Round(value * 255f), 0, 255);

    public void Clear(Color color)
    {
        _canvas.Clear(ToSk(color));
    }

    /// <summary>Draws a drawable into <paramref name="destinationRectangle"/> using the whole source.</summary>
    /// <summary>Draws the image at its own size, at the origin.</summary>
    /// <summary>Draws an effect's flattened output, as Win2D does for effect graphs.</summary>
    public void DrawImage(SkiaEffect effect)
    {
        using var image = effect.ToSkImage();
        _canvas.DrawImage(image, 0, 0, new SKSamplingOptions(SKFilterMode.Linear));
    }

    /// <summary>Draws an effect's output at an offset; the shadow painter relies on this.</summary>
    public void DrawImage(SkiaEffect effect, Vector2 offset)
    {
        using var image = effect.ToSkImage();
        _canvas.DrawImage(image, offset.X, offset.Y, new SKSamplingOptions(SKFilterMode.Linear));
    }

    /// <summary>Win2D <c>CreateLayer</c>: the layer's opacity applies until it is disposed.</summary>
    public CanvasActiveLayer CreateLayer(float opacity, ICanvasImage? clip = null)
    {
        var saveCount = _canvas.SaveLayer(new SKPaint { Color = SKColors.White.WithAlpha((byte)Math.Clamp(opacity * 255f, 0, 255)) });
        return new CanvasActiveLayer(_canvas, saveCount);
    }

/// <summary>Fills a rectangle with a Win2D brush; the paint carries the gradient.</summary>
    public void FillRectangle(float x, float y, float w, float h, global::Microsoft.Graphics.Canvas.Brushes.CanvasLinearGradientBrush brush)
    {
        using SKPaint paint = brush.CreatePaint(new Vector2(x, y), new Vector2(w, h));
        _canvas.DrawRect(x, y, w, h, paint);
    }

    public void DrawImage(ICanvasImage image, float x, float y) => DrawImage(image, new Rect(x, y, 0, 0), Rect.Empty);

    public void DrawImage(ICanvasImage image, Rect destinationRectangle) => DrawImage(image, destinationRectangle, Rect.Empty);

    public void DrawImage(ICanvasImage image)
    {
        var size = image.Size;
        DrawImage(image, new Rect(0, 0, size.Width, size.Height), new Rect(0, 0, size.Width, size.Height));
    }

    /// <summary>Win2D <c>CanvasTextAntialiasing</c>; Skia always antialiases glyphs.</summary>
    public CanvasTextAntialiasing TextAntialiasing { get; set; } = CanvasTextAntialiasing.Auto;

    /// <summary>Win2D <c>CanvasUnits</c>; the Skia backend always works in DIPs.</summary>
    public CanvasUnits Units { get; set; } = CanvasUnits.Dips;

    public void DrawImage(ICanvasImage image, Rect destinationRectangle, Rect sourceRectangle, float opacity = 1f, CanvasImageInterpolation interpolation = CanvasImageInterpolation.Linear)
    {
        ArgumentNullException.ThrowIfNull(image);
        using SKImage skia = image.ToSkImage();
        using var paint = new SKPaint
        {
            IsAntialias = Antialias,
            Color = SKColors.White.WithAlpha((byte)Math.Clamp(opacity * 255f, 0f, 255f)),
        };
        // Win2D treats an empty source rectangle as "the whole image".
        if (sourceRectangle.Width <= 0 || sourceRectangle.Height <= 0)
        {
            sourceRectangle = new Rect(0, 0, skia.Width, skia.Height);
        }
        if (destinationRectangle.Width <= 0 || destinationRectangle.Height <= 0)
        {
            destinationRectangle = new Rect(destinationRectangle.X, destinationRectangle.Y, skia.Width, skia.Height);
        }
        var source = new SKRect((float)sourceRectangle.X, (float)sourceRectangle.Y,
                                (float)(sourceRectangle.X + sourceRectangle.Width),
                                (float)(sourceRectangle.Y + sourceRectangle.Height));
        var destination = new SKRect((float)destinationRectangle.X, (float)destinationRectangle.Y,
                                     (float)(destinationRectangle.X + destinationRectangle.Width),
                                     (float)(destinationRectangle.Y + destinationRectangle.Height));
        _canvas.DrawImage(skia, source, destination, ToSampling(interpolation), paint);
    }

    /// <summary>Draws a drawable at a point in its natural size.</summary>
    public void DrawImage(ICanvasImage image, float x, float y, Rect sourceRectangle, float opacity = 1f, CanvasImageInterpolation interpolation = CanvasImageInterpolation.Linear)
    {
        DrawImage(image, new Rect(x, y, sourceRectangle.Width, sourceRectangle.Height), sourceRectangle, opacity, interpolation);
    }

    public void FillRectangle(Rect rectangle, Color color)
    {
        using var paint = new SKPaint { IsAntialias = Antialias, Color = ToSk(color), Style = SKPaintStyle.Fill };
        _canvas.DrawRect(ToSk(rectangle), paint);
    }

    public void DrawRectangle(Rect rectangle, Color color, float strokeWidth = 1f)
    {
        using var paint = new SKPaint { IsAntialias = Antialias, Color = ToSk(color), Style = SKPaintStyle.Stroke, StrokeWidth = strokeWidth };
        _canvas.DrawRect(ToSk(rectangle), paint);
    }

    public void DrawLine(float x0, float y0, float x1, float y1, Color color, float strokeWidth = 1f)
    {
        using var paint = new SKPaint { IsAntialias = Antialias, Color = ToSk(color), Style = SKPaintStyle.Stroke, StrokeWidth = strokeWidth };
        _canvas.DrawLine(x0, y0, x1, y1, paint);
    }

    public void FillGeometry(CanvasGeometry geometry, Color color)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        using var paint = new SKPaint { IsAntialias = Antialias, Color = ToSk(color), Style = SKPaintStyle.Fill };
        _canvas.DrawPath(geometry.ToSkPath(), paint);
    }

    public void DrawGeometry(CanvasGeometry geometry, Color color, float strokeWidth = 1f)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        using var paint = new SKPaint { IsAntialias = Antialias, Color = ToSk(color), Style = SKPaintStyle.Stroke, StrokeWidth = strokeWidth };
        _canvas.DrawPath(geometry.ToSkPath(), paint);
    }

    public void DrawTextLayout(CanvasTextLayout textLayout, Vector2 point, Color color) =>
        DrawTextLayout(textLayout, point.X, point.Y, color);

    public void DrawTextLayout(CanvasTextLayout textLayout, float x, float y, Color color)
    {
        ArgumentNullException.ThrowIfNull(textLayout);
        textLayout.Draw(_canvas, x, y, ToSk(color), Antialias);
    }

    internal static SKColor ToSk(Color color) => new(color.R, color.G, color.B, color.A);

    internal static SKRect ToSk(Rect rect) => new((float)rect.X, (float)rect.Y, (float)(rect.X + rect.Width), (float)(rect.Y + rect.Height));

    // SkiaSharp 3 dropped SKFilterQuality; sampling is now explicit per draw call.
    private static SKSamplingOptions ToSampling(CanvasImageInterpolation interpolation) => interpolation switch
    {
        CanvasImageInterpolation.NearestNeighbor => new SKSamplingOptions(SKFilterMode.Nearest, SKMipmapMode.None),
        CanvasImageInterpolation.Cubic or CanvasImageInterpolation.HighQualityCubic =>
            new SKSamplingOptions(SKCubicResampler.Mitchell),
        _ => new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear),
    };

    public void Dispose()
    {
        if (_ownsSurface)
        {
            _surface?.Dispose();
        }
    }
}

/// <summary>Win2D <c>CanvasBlend</c>, the two modes upstream uses.</summary>
public enum CanvasBlend
{
    SourceOver = 0,
    SourceCopy = 1,
    Min = 2,
    Add = 3,
}

/// <summary>Handle for <see cref="CanvasDrawingSession.CreateLayer"/>; disposing ends the layer.</summary>
public sealed class CanvasActiveLayer : IDisposable
{
    private readonly SKCanvas _canvas;
    private readonly int _saveCount;

    internal CanvasActiveLayer(SKCanvas canvas, int saveCount)
    {
        _canvas = canvas;
        _saveCount = saveCount;
    }

    public void Dispose() => _canvas.RestoreToCount(_saveCount);
}
