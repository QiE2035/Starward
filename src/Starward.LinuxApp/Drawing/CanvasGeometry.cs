// CanvasGeometry: Win2D's path type, implemented over SKPath.
//
// Responsible for: carrying a Skia path and the factory methods upstream calls (rectangle, rounded
//                  rectangle, circle, from a path), so FillGeometry/DrawGeometry have something to draw.
// Not responsible for: rendering a geometry on its own.
// Update when: an upstream file calls a geometry factory that is missing here.

using System;
using Microsoft.Graphics.Canvas;
using SkiaSharp;
using Windows.Foundation;

namespace Microsoft.Graphics.Canvas.Geometry;

/// <summary>Win2D <c>CanvasGeometry</c> over <see cref="SKPath"/>.</summary>
public sealed class CanvasGeometry : ICanvasImage, global::Windows.Graphics.IGeometrySource2D, IDisposable
{
    private readonly SKPath _path;

    /// <summary>Geometry carries no raster; the seam reports an empty surface for layer clipping.</summary>
    public Rect Bounds => Rect.Empty;

    public Size Size => Size.Empty;

    public BitmapSize SizeInPixels => new(0, 0);

    public SKImage ToSkImage() => SKImage.Create(new SKImageInfo(1, 1));

    private CanvasGeometry(SKPath path)
    {
        _path = path;
    }

    internal SKPath ToSkPath() => _path;

    public static CanvasGeometry CreateRectangle(float x, float y, float width, float height)
    {
        var path = new SKPath();
        path.AddRect(new SKRect(x, y, x + width, y + height));
        return new CanvasGeometry(path);
    }

    // Win2D's factories take the resource creator first; the device is unused here but keeps call sites unchanged.
    public static CanvasGeometry CreateRectangle(CanvasDevice device, float x, float y, float width, float height)
        => CreateRectangle(x, y, width, height);

    public static CanvasGeometry CreateRoundedRectangle(CanvasDevice device, float x, float y, float width, float height, float radiusX, float radiusY)
        => CreateRoundedRectangle(x, y, width, height, radiusX, radiusY);

    public static CanvasGeometry CreateCircle(CanvasDevice device, float x, float y, float radius)
        => CreateCircle(x, y, radius);

    public static CanvasGeometry CreateCircle(CanvasDevice device, System.Numerics.Vector2 center, float radius)
        => CreateCircle(center.X, center.Y, radius);

    /// <summary>
    /// Win2D's boolean op; Skia's <c>SKPath.Op</c> is the same operation with the same semantics.
    /// </summary>
    public CanvasGeometry CombineWith(CanvasGeometry other, System.Numerics.Matrix3x2 transform, CanvasGeometryCombine combine)
    {
        ArgumentNullException.ThrowIfNull(other);
        using var a = new SKPath(_path);
        using var b = new SKPath(other._path);
        if (transform != System.Numerics.Matrix3x2.Identity)
        {
            a.Transform(ToSKMatrix(transform));
        }
        var result = new SKPath();
        if (!a.Op(b, combine switch
        {
            CanvasGeometryCombine.Union => SKPathOp.Union,
            CanvasGeometryCombine.Intersect => SKPathOp.Intersect,
            CanvasGeometryCombine.Xor => SKPathOp.Xor,
            CanvasGeometryCombine.Exclude => SKPathOp.Difference,
            _ => SKPathOp.Union,
        }, result))
        {
            throw new InvalidOperationException($"Skia rejected the {combine} operation.");
        }
        return new CanvasGeometry(result);
    }

    private static SKMatrix ToSKMatrix(System.Numerics.Matrix3x2 m) => new SKMatrix
    {
        ScaleX = m.M11,
        SkewY = m.M12,
        SkewX = m.M21,
        ScaleY = m.M22,
        TransX = m.M31,
        TransY = m.M32,
        Persp0 = 0,
        Persp1 = 0,
        Persp2 = 1,
    };

    public static CanvasGeometry CreateRoundedRectangle(float x, float y, float width, float height, float radiusX, float radiusY)
    {
        var path = new SKPath();
        path.AddRoundRect(new SKRect(x, y, x + width, y + height), radiusX, radiusY);
        return new CanvasGeometry(path);
    }

    public static CanvasGeometry CreateCircle(float x, float y, float radius)
    {
        var path = new SKPath();
        path.AddCircle(x, y, radius);
        return new CanvasGeometry(path);
    }

    /// <summary>Finishes a builder into a geometry; the builder's path is copied.</summary>
    public static CanvasGeometry CreatePath(CanvasPathBuilder pathBuilder)
    {
        ArgumentNullException.ThrowIfNull(pathBuilder);
        return new CanvasGeometry(new SKPath(pathBuilder.ToSkPath()));
    }

    /// <summary>Seam escape hatch: wraps an existing Skia path so callers can build any shape.</summary>
    public static CanvasGeometry FromSkPath(SKPath path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return new CanvasGeometry(path);
    }

    public void Dispose() => _path.Dispose();
}
