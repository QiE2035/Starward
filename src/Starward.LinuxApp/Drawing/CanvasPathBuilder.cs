// CanvasPathBuilder: Win2D's path builder, implemented over SKPath.
//
// Responsible for: the figure commands upstream issues (BeginFigure, AddLine, AddArc, AddCubicBezier,
//                  EndFigure) and handing the finished path to CanvasGeometry.CreatePath.
// Not responsible for: boolean combinations or dashed geometry.
// Update when: an upstream file calls a builder member that is missing here.

using System;
using System.Numerics;
using SkiaSharp;
using Windows.Foundation;

namespace Microsoft.Graphics.Canvas.Geometry;

/// <summary>Win2D <c>CanvasPathBuilder</c> over <see cref="SKPath"/>.</summary>
public sealed class CanvasPathBuilder : IDisposable
{
    private readonly SKPath _path = new();
    private bool _figureOpen;

    public CanvasPathBuilder(CanvasDevice device)
    {
        _ = device;
    }

    public void BeginFigure(float x, float y) => BeginFigure(new Vector2(x, y));

    public void BeginFigure(Vector2 point)
    {
        if (_figureOpen)
        {
            _path.Close();
        }

        _path.MoveTo(point.X, point.Y);
        _figureOpen = true;
    }

    public void AddLine(float x, float y) => AddLine(new Vector2(x, y));

    public void AddLine(Vector2 point) => _path.LineTo(point.X, point.Y);

    public void AddCubicBezier(Vector2 controlPoint1, Vector2 controlPoint2, Vector2 endPoint) =>
        _path.CubicTo(controlPoint1.X, controlPoint1.Y, controlPoint2.X, controlPoint2.Y, endPoint.X, endPoint.Y);

    public void AddQuadraticBezier(Vector2 controlPoint, Vector2 endPoint) =>
        _path.QuadTo(controlPoint.X, controlPoint.Y, endPoint.X, endPoint.Y);

    public void AddArc(Vector2 centerPoint, float radiusX, float radiusY, float startAngle, float sweepAngle) =>
        _path.ArcTo(new SKRect(centerPoint.X - radiusX, centerPoint.Y - radiusY, centerPoint.X + radiusX, centerPoint.Y + radiusY), startAngle, sweepAngle, false);

    public void EndFigure(CanvasFigureLoop figureLoop)
    {
        if (figureLoop == CanvasFigureLoop.Closed)
        {
            _path.Close();
        }

        _figureOpen = false;
    }

    internal SKPath ToSkPath() => _path;

    public void Dispose() => _path.Dispose();
}

/// <summary>Win2D <c>CanvasFigureLoop</c>.</summary>
public enum CanvasFigureLoop
{
    Open = 0,
    Closed = 1,
}

/// <summary>Win2D <c>CanvasGeometryCombine</c>.</summary>
public enum CanvasGeometryCombine
{
    Union = 0,
    Intersect = 1,
    Xor = 2,
    Exclude = 3,
}
